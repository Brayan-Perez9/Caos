using NUnit.Framework;
using Caos.Net;

namespace Caos.Tests
{
    public class CaosRoomCodeTests
    {
        [Test]
        public void BuildAndParse_PublicIpAddress_RoundTrips()
        {
            string code = CaosRoomCode.Build("203.0.113.7", 7777);

            Assert.IsTrue(CaosRoomCode.TryParse(code, out string host, out int port));
            Assert.AreEqual("203.0.113.7", host);
            Assert.AreEqual(7777, port);
        }

        [Test]
        public void TryParse_DirectEndpoints_AcceptIpAndDdns()
        {
            Assert.IsTrue(CaosRoomCode.TryParse("203.0.113.9:8123", out string host, out int port));
            Assert.AreEqual("203.0.113.9", host);
            Assert.AreEqual(8123, port);

            Assert.IsTrue(CaosRoomCode.TryParse("micasa.ddns.net:7777", out host, out port));
            Assert.AreEqual("micasa.ddns.net", host);
            Assert.AreEqual(7777, port);
        }

        [Test]
        public void IsPublicIPv4_DiscardsPrivateLoopbackAndCgnat()
        {
            Assert.IsFalse(CaosRoomCode.IsPublicIPv4("127.0.0.1"));
            Assert.IsFalse(CaosRoomCode.IsPublicIPv4("10.0.0.1"));
            Assert.IsFalse(CaosRoomCode.IsPublicIPv4("172.16.0.1"));
            Assert.IsFalse(CaosRoomCode.IsPublicIPv4("172.31.255.255"));
            Assert.IsFalse(CaosRoomCode.IsPublicIPv4("192.168.1.5"));
            Assert.IsFalse(CaosRoomCode.IsPublicIPv4("100.64.0.1"));
            Assert.IsFalse(CaosRoomCode.IsPublicIPv4("169.254.2.3"));

            Assert.IsTrue(CaosRoomCode.IsPublicIPv4("8.8.8.8"));
            Assert.IsTrue(CaosRoomCode.IsPublicIPv4("172.32.0.1"));
        }
    }
}
