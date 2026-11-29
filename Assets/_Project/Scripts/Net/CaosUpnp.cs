using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Text;
using System.Xml.Linq;

namespace Caos.Net
{
    /// <summary>
    /// Abre el puerto TCP del anfitrión en el router. Prueba UPnP IGD y, si
    /// no está disponible, NAT-PMP en el gateway. No usa servidores externos:
    /// solo habla con el router de la red. Si nada funciona o hay CGNAT,
    /// devuelve un error claro y el juego cae al código de LAN.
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

        sealed class NatPmpResult
        {
            public bool Success;
            public string Error = string.Empty;
            public IPAddress Gateway;
            public string ExternalIp = string.Empty;
            public int ExternalPort;
        }

        enum ForwardMethod { None, Upnp, NatPmp }

        static readonly string[] SearchTargets =
        {
            "urn:schemas-upnp-org:device:InternetGatewayDevice:1",
            "urn:schemas-upnp-org:device:InternetGatewayDevice:2",
        };
        const string MappingDescription = "Caos Express";
        const int NatPmpPort = 5351;
        const int NatPmpLifetime = 7200;

        static ForwardMethod _lastMethod;
        static string _lastControlUrl;
        static string _lastServiceType;
        static int _lastExternalPort;
        static IPAddress _lastGateway;
        static int _lastInternalPort;

        public static Result Forward(int internalPort)
        {
            var result = new Result { ExternalPort = internalPort };
            string upnpError = string.Empty;

            try
            {
                string location = Discover();
                if (string.IsNullOrEmpty(location))
                {
                    upnpError = "UPnP no encontrado en la red.";
                }
                else
                {
                    Service service = ReadService(location);
                    if (service == null)
                    {
                        upnpError = "El router no expone WANIPConnection/WANPPPConnection.";
                    }
                    else
                    {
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

                                _lastMethod = ForwardMethod.Upnp;
                                _lastControlUrl = service.Control.AbsoluteUri;
                                _lastServiceType = service.Type;
                                _lastExternalPort = externalPort;
                                return result;
                            }
                        }

                        upnpError = string.IsNullOrEmpty(lastError)
                            ? "El router rechazó el reenvío UPnP."
                            : lastError;
                    }
                }
            }
            catch (Exception exception)
            {
                upnpError = exception.Message;
            }

            // Plan B: routers que desactivan UPnP suelen responder a NAT-PMP.
            NatPmpResult nat = ForwardNatPmp(internalPort);
            if (nat.Success)
            {
                result.Success = true;
                result.Error = string.Empty;
                result.ExternalPort = nat.ExternalPort;
                result.RouterIp = nat.Gateway != null ? nat.Gateway.ToString() : string.Empty;
                result.RouterExternalIp = nat.ExternalIp;

                _lastMethod = ForwardMethod.NatPmp;
                _lastGateway = nat.Gateway;
                _lastInternalPort = internalPort;
                _lastExternalPort = nat.ExternalPort;
                return result;
            }

            result.Error = string.IsNullOrEmpty(upnpError)
                ? nat.Error
                : upnpError + " " + nat.Error;
            return result;
        }

        public static bool DeleteForward()
        {
            bool deleted = false;

            if (_lastMethod == ForwardMethod.Upnp &&
                !string.IsNullOrEmpty(_lastControlUrl) &&
                !string.IsNullOrEmpty(_lastServiceType) &&
                _lastExternalPort > 0)
            {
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
                    deleted = true;
                }
                catch
                {
                    deleted = false;
                }
            }
            else if (_lastMethod == ForwardMethod.NatPmp &&
                     _lastGateway != null && _lastExternalPort > 0)
            {
                try
                {
                    deleted = DeleteNatPmp(_lastGateway, _lastInternalPort, _lastExternalPort);
                }
                catch
                {
                    deleted = false;
                }
            }

            _lastMethod = ForwardMethod.None;
            _lastControlUrl = null;
            _lastServiceType = null;
            _lastExternalPort = 0;
            _lastGateway = null;
            _lastInternalPort = 0;
            return deleted;
        }

        // ------------------------------------------------------ NAT-PMP / PCP

        static NatPmpResult ForwardNatPmp(int internalPort)
        {
            var result = new NatPmpResult();
            IPAddress gateway = GatewayAddress();
            if (gateway == null)
            {
                result.Error = "No se encontró la puerta de enlace IPv4.";
                return result;
            }
            result.Gateway = gateway;

            byte[] addressReply = NatPmpRequest(gateway, new byte[] { 0, 0 }, 128,
                out string addressError);
            if (addressReply == null || addressReply.Length < 12)
            {
                result.Error = string.IsNullOrEmpty(addressError)
                    ? "NAT-PMP no respondió."
                    : addressError;
                return result;
            }

            int addressResult = ReadUInt16(addressReply, 2);
            if (addressResult != 0)
            {
                result.Error = "NAT-PMP no dio la IP pública: " + NatPmpError(addressResult);
                return result;
            }

            result.ExternalIp = new IPAddress(new[]
            {
                addressReply[8], addressReply[9], addressReply[10], addressReply[11]
            }).ToString();

            byte[] mapRequest = new byte[12];
            mapRequest[0] = 0;
            mapRequest[1] = 2; // 2 = mapear TCP
            WriteUInt16(mapRequest, 4, (ushort)internalPort);
            WriteUInt16(mapRequest, 6, (ushort)internalPort);
            WriteUInt32(mapRequest, 8, NatPmpLifetime);

            byte[] mapReply = NatPmpRequest(gateway, mapRequest, 130, out string mapError);
            if (mapReply == null || mapReply.Length < 16)
            {
                result.Error = string.IsNullOrEmpty(mapError)
                    ? "NAT-PMP no abrió el puerto."
                    : mapError;
                return result;
            }

            int mapResult = ReadUInt16(mapReply, 2);
            if (mapResult != 0)
            {
                result.Error = "NAT-PMP rechazó el puerto: " + NatPmpError(mapResult);
                return result;
            }

            result.ExternalPort = ReadUInt16(mapReply, 10);
            if (result.ExternalPort < 1 || result.ExternalPort > 65535)
            {
                result.Error = "NAT-PMP devolvió un puerto no válido.";
                return result;
            }

            result.Success = true;
            result.Error = string.Empty;
            return result;
        }

        static bool DeleteNatPmp(IPAddress gateway, int internalPort, int externalPort)
        {
            byte[] request = new byte[12];
            request[0] = 0;
            request[1] = 2;
            WriteUInt16(request, 4, (ushort)internalPort);
            WriteUInt16(request, 6, 0);
            WriteUInt32(request, 8, 0);

            byte[] reply = NatPmpRequest(gateway, request, 130, out _);
            return reply != null && reply.Length >= 4 && ReadUInt16(reply, 2) == 0;
        }

        static byte[] NatPmpRequest(IPAddress gateway, byte[] payload,
            int expectedOpcode, out string error)
        {
            error = string.Empty;
            int[] waits = { 250, 500, 1000, 2000 };
            var target = new IPEndPoint(gateway, NatPmpPort);

            using (var udp = new UdpClient(0, AddressFamily.InterNetwork))
            {
                foreach (int wait in waits)
                {
                    udp.Client.ReceiveTimeout = wait;
                    try
                    {
                        udp.Send(payload, payload.Length, target);
                        var from = new IPEndPoint(IPAddress.Any, 0);
                        byte[] data = udp.Receive(ref from);

                        if (!from.Address.Equals(gateway)) continue;
                        if (data.Length >= 4 && data[0] == 0 &&
                            data[1] == (byte)expectedOpcode) return data;
                    }
                    catch (SocketException exception)
                    {
                        if (exception.SocketErrorCode == SocketError.ConnectionRefused ||
                            exception.SocketErrorCode == SocketError.ConnectionReset)
                        {
                            error = "El gateway cerró NAT-PMP (puerto 5351).";
                            break;
                        }
                        error = exception.Message;
                    }
                    catch (Exception exception)
                    {
                        error = exception.Message;
                        break;
                    }
                }
            }

            return null;
        }

        static IPAddress GatewayAddress()
        {
            try
            {
                foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (nic.OperationalStatus != OperationalStatus.Up) continue;
                    foreach (var gateway in nic.GetIPProperties().GatewayAddresses)
                    {
                        if (gateway.Address != null &&
                            gateway.Address.AddressFamily == AddressFamily.InterNetwork &&
                            !gateway.Address.Equals(IPAddress.Any))
                            return gateway.Address;
                    }
                }
            }
            catch
            {
                // Sin información de interfaces: no hay NAT-PMP posible.
            }
            return null;
        }

        static string NatPmpError(int code)
        {
            switch (code)
            {
                case 1: return "versión no soportada";
                case 2: return "desautorizado en el router";
                case 3: return "fallo de red del router";
                case 4: return "sin puertos libres";
                case 5: return "operación no soportada";
                default: return "código " + code;
            }
        }

        static int ReadUInt16(byte[] data, int offset)
        {
            return (data[offset] << 8) | data[offset + 1];
        }

        static void WriteUInt16(byte[] data, int offset, ushort value)
        {
            data[offset] = (byte)(value >> 8);
            data[offset + 1] = (byte)value;
        }

        static void WriteUInt32(byte[] data, int offset, uint value)
        {
            data[offset] = (byte)(value >> 24);
            data[offset + 1] = (byte)(value >> 16);
            data[offset + 2] = (byte)(value >> 8);
            data[offset + 3] = (byte)value;
        }

        static string Discover()
        {
            var endpoint = new IPEndPoint(IPAddress.Parse("239.255.255.250"), 1900);

            using (var udp = new UdpClient())
            {
                udp.Client.ReceiveTimeout = 1200;

                foreach (string target in SearchTargets)
                {
                    byte[] request = Encoding.ASCII.GetBytes(
                        "M-SEARCH * HTTP/1.1\r\n" +
                        "HOST: 239.255.255.250:1900\r\n" +
                        "MAN: \"ssdp:discover\"\r\n" +
                        "MX: 2\r\n" +
                        "ST: " + target + "\r\n" +
                        "\r\n");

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
                    (!type.Contains("WANIPConnection:") &&
                     !type.Contains("WANPPPConnection:"))) continue;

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
