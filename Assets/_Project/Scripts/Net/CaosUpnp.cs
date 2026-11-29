using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Xml.Linq;

namespace Caos.Net
{
    /// <summary>
    /// Abre el puerto TCP del anfitrión en el router mediante UPnP IGD.
    /// No añade dependencias ni servidores: solo habla con el gateway de la red.
    /// Si el router no tiene UPnP o el ISP usa CGNAT, Devuelve un error claro
    /// y el juego cae al código de LAN.
    /// </summary>
    public static class CaosUpnp
    {
        public sealed class Result
        {
            public bool Success;
            public string Error = string.Empty;
            public int ExternalPort;
            public string RouterIp = string.Empty;
            public string RouterExternalIp = string.Empty;
        }

        sealed class Service
        {
            public Uri Control;
            public string Type;
        }

        const string SearchTarget = "urn:schemas-upnp-org:device:InternetGatewayDevice:1";
        const string MappingDescription = "Caos Express";

        static string _lastControlUrl;
        static string _lastServiceType;
        static int _lastExternalPort;

        public static Result Forward(int internalPort)
        {
            var result = new Result { ExternalPort = internalPort };

            try
            {
                string location = Discover();
                if (string.IsNullOrEmpty(location))
                {
                    result.Error = "UPnP no encontrado en la red.";
                    return result;
                }

                Service service = ReadService(location);
                if (service == null)
                {
                    result.Error = "El router no expone WANIPConnection/WANPPPConnection.";
                    return result;
                }

                string routerIp = new Uri(location).Host;
                string internalIp = FindLocalIpFor(routerIp);
                result.RouterIp = routerIp;

                string lastError = string.Empty;
                for (int attempt = 0; attempt < 20; attempt++)
                {
                    int externalPort = internalPort + attempt;
                    if (externalPort > 65535) break;

                    if (AddMapping(service, externalPort, internalPort, internalIp, out lastError))
                    {
                        result.Success = true;
                        result.Error = string.Empty;
                        result.ExternalPort = externalPort;
                        result.RouterExternalIp = GetExternalIp(service);

                        _lastControlUrl = service.Control.AbsoluteUri;
                        _lastServiceType = service.Type;
                        _lastExternalPort = externalPort;
                        return result;
                    }
                }

                result.Error = string.IsNullOrEmpty(lastError)
                    ? "El router rechazó el reenvío de puerto."
                    : lastError;
            }
            catch (Exception exception)
            {
                result.Error = exception.Message;
            }

            return result;
        }

        public static bool DeleteForward()
        {
            if (string.IsNullOrEmpty(_lastControlUrl) ||
                string.IsNullOrEmpty(_lastServiceType) ||
                _lastExternalPort <= 0) return false;

            try
            {
                var service = new Service
                {
                    Control = new Uri(_lastControlUrl),
                    Type = _lastServiceType,
                };

                string body =
                    $"<u:DeletePortMapping xmlns:u=\"{Escape(service.Type)}\">" +
                    "<NewRemoteHost></NewRemoteHost>" +
                    $"<NewExternalPort>{_lastExternalPort}</NewExternalPort>" +
                    "<NewProtocol>TCP</NewProtocol>" +
                    "</u:DeletePortMapping>";

                Soap(service, "DeletePortMapping", body);
                return true;
            }
            catch
            {
                return false;
            }
            finally
            {
                _lastControlUrl = null;
                _lastServiceType = null;
                _lastExternalPort = 0;
            }
        }

        static string Discover()
        {
            var endpoint = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);
            byte[] request = Encoding.ASCII.GetBytes(
                "M-SEARCH * HTTP/1.1\r\n" +
                "HOST: 239.255.255.250:1900\r\n" +
                "MAN: \"ssdp:discover\"\r\n" +
                "MX: 2\r\n" +
                "ST: " + SearchTarget + "\r\n" +
                "\r\n");

            using (var udp = new UdpClient())
            {
                udp.Client.ReceiveTimeout = 1200;

                for (int send = 0; send < 2; send++)
                {
                    udp.Send(request, request.Length, endpoint);
                    DateTime deadline = DateTime.Now.AddSeconds(2);

                    while (DateTime.Now < deadline)
                    {
                        try
                        {
                            var remote = new IPEndPoint(IPAddress.Any, 0);
                            byte[] data = udp.Receive(ref remote);
                            string location = Header(Encoding.ASCII.GetString(data), "LOCATION");
                            if (!string.IsNullOrEmpty(location)) return location.Trim();
                        }
                        catch (SocketException)
                        {
                            break;
                        }
                    }
                }
            }

            return string.Empty;
        }

        static string Header(string response, string name)
        {
            foreach (string line in response.Split('\n'))
            {
                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                if (line.Substring(0, colon).Trim()
                        .Equals(name, StringComparison.OrdinalIgnoreCase))
                    return line.Substring(colon + 1).Trim();
            }
            return string.Empty;
        }

        static Service ReadService(string location)
        {
            XDocument document = XDocument.Parse(Download(location));
            foreach (XElement element in document.Descendants()
                         .Where(item => item.Name.LocalName == "service"))
            {
                string type = Child(element, "serviceType");
                if (string.IsNullOrEmpty(type) ||
                    (!type.Contains("WANIPConnection:1") &&
                     !type.Contains("WANPPPConnection:1"))) continue;

                string control = Child(element, "controlURL");
                if (string.IsNullOrEmpty(control)) continue;

                return new Service
                {
                    Control = new Uri(new Uri(location), control),
                    Type = type.Trim(),
                };
            }
            return null;
        }

        static string Child(XElement parent, string localName)
        {
            XElement child = parent.Descendants()
                .FirstOrDefault(item => item.Name.LocalName == localName);
            return child != null ? child.Value : string.Empty;
        }

        static string Download(string address)
        {
            var request = (HttpWebRequest)WebRequest.Create(address);
            request.Timeout = 4000;
            request.ReadWriteTimeout = 4000;

            using (var response = request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream()))
                return reader.ReadToEnd();
        }

        static bool AddMapping(Service service, int externalPort, int internalPort,
            string internalIp, out string error)
        {
            error = string.Empty;

            string body =
                $"<u:AddPortMapping xmlns:u=\"{Escape(service.Type)}\">" +
                "<NewRemoteHost></NewRemoteHost>" +
                $"<NewExternalPort>{externalPort}</NewExternalPort>" +
                "<NewProtocol>TCP</NewProtocol>" +
                $"<NewInternalPort>{internalPort}</NewInternalPort>" +
                $"<NewInternalClient>{Escape(internalIp)}</NewInternalClient>" +
                "<NewEnabled>1</NewEnabled>" +
                $"<NewPortMappingDescription>{MappingDescription}</NewPortMappingDescription>" +
                "<NewLeaseDuration>3600</NewLeaseDuration>" +
                "</u:AddPortMapping>";

            try
            {
                string response = Soap(service, "AddPortMapping", body);
                if (response.Contains("Fault"))
                {
                    error = "El router devolvió un error SOAP.";
                    return false;
                }
                return response.Contains("AddPortMappingResponse");
            }
            catch (Exception exception)
            {
                error = exception.Message;
                return false;
            }
        }

        static string GetExternalIp(Service service)
        {
            try
            {
                string body =
                    $"<u:GetExternalIPAddress xmlns:u=\"{Escape(service.Type)}\" />";
                string response = Soap(service, "GetExternalIPAddress", body);
                XDocument document = XDocument.Parse(response);
                return Child(document.Root, "NewExternalIPAddress");
            }
            catch
            {
                return string.Empty;
            }
        }

        static string Soap(Service service, string action, string body)
        {
            string envelope =
                "<?xml version=\"1.0\" encoding=\"utf-8\"?>" +
                "<s:Envelope xmlns:s=\"http://schemas.xmlsoap.org/soap/envelope/\" " +
                "s:encodingStyle=\"http://schemas.xmlsoap.org/soap/encoding/\">" +
                "<s:Body>" + body + "</s:Body></s:Envelope>";

            byte[] bytes = Encoding.UTF8.GetBytes(envelope);
            var request = (HttpWebRequest)WebRequest.Create(service.Control);
            request.Method = "POST";
            request.ContentType = "text/xml; charset=\"utf-8\"";
            request.Headers["SOAPACTION"] = "\"" + service.Type + "#" + action + "\"";
            request.Timeout = 5000;
            request.ReadWriteTimeout = 5000;
            request.ContentLength = bytes.Length;

            using (var stream = request.GetRequestStream())
                stream.Write(bytes, 0, bytes.Length);

            using (var response = request.GetResponse())
            using (var reader = new StreamReader(response.GetResponseStream()))
                return reader.ReadToEnd();
        }

        static string FindLocalIpFor(string routerIp)
        {
            if (IPAddress.TryParse(routerIp, out var router) &&
                router.AddressFamily == AddressFamily.InterNetwork)
            {
                byte[] expected = router.GetAddressBytes();
                foreach (string candidate in CaosRoomCode.LocalAddresses())
                {
                    if (!IPAddress.TryParse(candidate, out var address) ||
                        address.AddressFamily != AddressFamily.InterNetwork) continue;

                    byte[] bytes = address.GetAddressBytes();
                    if (bytes[0] == expected[0] && bytes[1] == expected[1] &&
                        bytes[2] == expected[2]) return candidate;
                }
            }
            return CaosRoomCode.LocalAddress();
        }

        static string Escape(string value)
        {
            return (value ?? string.Empty)
                .Replace("&", "&amp;")
                .Replace("<", "&lt;")
                .Replace(">", "&gt;")
                .Replace("\"", "&quot;")
                .Replace("'", "&apos;");
        }
    }
}
