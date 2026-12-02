using Merso.One.Editor;
using NUnit.Framework;

namespace Merso.One.Tests
{
    public class ConnectionErrorMapperTests
    {
        [Test]
        public void NetworkOrZeroStatus_MapsToCannotConnect()
        {
            Assert.AreEqual(
                ConnectionErrorMapper.NetworkMessage,
                ConnectionErrorMapper.MapHttpOrNetwork(true, 0));
            Assert.AreEqual(
                ConnectionErrorMapper.NetworkMessage,
                ConnectionErrorMapper.MapHttpOrNetwork(true, 500));
            Assert.AreEqual(
                ConnectionErrorMapper.NetworkMessage,
                ConnectionErrorMapper.MapHttpOrNetwork(false, 0));
        }

        [Test]
        public void Status401_MapsToInvalidApiKey()
        {
            Assert.AreEqual(
                ConnectionErrorMapper.UnauthorizedMessage,
                ConnectionErrorMapper.MapHttpOrNetwork(false, 401));
        }

        [Test]
        public void Status403_MapsToRejectedByServer()
        {
            Assert.AreEqual(
                ConnectionErrorMapper.ForbiddenMessage,
                ConnectionErrorMapper.MapHttpOrNetwork(false, 403));
        }

        [Test]
        public void Status404_MapsToWrongUrl()
        {
            Assert.AreEqual(
                ConnectionErrorMapper.NotFoundMessage,
                ConnectionErrorMapper.MapHttpOrNetwork(false, 404));
        }

        [Test]
        public void OtherStatus_MapsToGenericHttp()
        {
            Assert.AreEqual("HTTP error 500", ConnectionErrorMapper.MapHttpOrNetwork(false, 500));
            Assert.AreEqual("HTTP error 429", ConnectionErrorMapper.MapHttpOrNetwork(false, 429));
        }

        [Test]
        public void IsCleartextHttp_DetectsHttpScheme()
        {
            Assert.IsTrue(ConnectionErrorMapper.IsCleartextHttp("http://telemetry.dev.merso.io"));
            Assert.IsTrue(ConnectionErrorMapper.IsCleartextHttp(" HTTP://example.com "));
            Assert.IsFalse(ConnectionErrorMapper.IsCleartextHttp("https://telemetry.dev.merso.io"));
            Assert.IsFalse(ConnectionErrorMapper.IsCleartextHttp(null));
            Assert.IsFalse(ConnectionErrorMapper.IsCleartextHttp(""));
        }
    }
}
