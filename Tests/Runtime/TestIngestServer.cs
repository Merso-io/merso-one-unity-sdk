#if UNITY_EDITOR || UNITY_STANDALONE
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Merso.One.Tests
{
    /// <summary>
    /// Minimal HTTP server on 127.0.0.1. HttpListener is not in the project's .NET Standard 2.0 profile.
    /// </summary>
    sealed class TestIngestServer : IDisposable
    {
        readonly TcpListener listener;
        readonly Thread thread;
        volatile bool stop;

        public TestIngestServer()
        {
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            Port = ((IPEndPoint)listener.LocalEndpoint).Port;
            thread = new Thread(Loop) { IsBackground = true, Name = "MersoTestIngest" };
            thread.Start();
        }

        public int Port { get; }
        public string Url => "http://127.0.0.1:" + Port + "/v1/ingest";
        public int Status { get; set; } = 202;
        public string Body { get; set; } = "{\"results\":[]}";
        public string ExtraHeaders { get; set; } = "";
        public int DelayMs { get; set; }
        public string LastApiKey { get; private set; }
        public string LastContentType { get; private set; }
        public string LastBody { get; private set; }
        public string LastPath { get; private set; }

        public static int ClosedPort()
        {
            var probe = new TcpListener(IPAddress.Loopback, 0);
            probe.Start();
            var port = ((IPEndPoint)probe.LocalEndpoint).Port;
            probe.Stop();
            return port;
        }

        public void Dispose()
        {
            stop = true;
            listener.Stop();
            thread.Join(1000);
        }

        void Loop()
        {
            while (!stop)
            {
                if (!listener.Pending())
                {
                    Thread.Sleep(10);
                    continue;
                }

                TcpClient client = null;
                try
                {
                    client = listener.AcceptTcpClient();
                    Handle(client);
                }
                catch (SocketException)
                {
                    if (stop)
                    {
                        return;
                    }
                }
                catch (ObjectDisposedException)
                {
                    return;
                }
                catch (IOException)
                {
                    if (stop)
                    {
                        return;
                    }
                }
                finally
                {
                    if (client != null)
                    {
                        client.Close();
                    }
                }
            }
        }

        void Handle(TcpClient client)
        {
            client.ReceiveTimeout = 3000;
            client.SendTimeout = 3000;
            using (var stream = client.GetStream())
            {
                var headerText = ReadHeaders(stream);
                if (headerText == null)
                {
                    return;
                }

                var headerLines = headerText.Split(new[] { "\r\n" }, StringSplitOptions.None);
                var requestLine = headerLines[0].Split(' ');
                LastPath = requestLine.Length > 1 ? requestLine[1] : "";
                var contentLength = 0;
                for (var i = 1; i < headerLines.Length; i++)
                {
                    var line = headerLines[i];
                    var split = line.IndexOf(':');
                    if (split <= 0)
                    {
                        continue;
                    }

                    var name = line.Substring(0, split).Trim();
                    var value = line.Substring(split + 1).Trim();
                    if (name.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                    {
                        int.TryParse(value, out contentLength);
                    }
                    else if (name.Equals("X-API-Key", StringComparison.OrdinalIgnoreCase))
                    {
                        LastApiKey = value;
                    }
                    else if (name.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
                    {
                        LastContentType = value;
                    }
                }

                LastBody = contentLength > 0
                    ? Encoding.UTF8.GetString(ReadExact(stream, contentLength))
                    : "";

                var waited = 0;
                while (waited < DelayMs && !stop)
                {
                    var step = Math.Min(50, DelayMs - waited);
                    Thread.Sleep(step);
                    waited += step;
                }

                var payload = Encoding.UTF8.GetBytes(Body ?? "");
                var head = "HTTP/1.1 " + Status + " X\r\n"
                    + "Content-Type: application/json\r\n"
                    + "Content-Length: " + payload.Length + "\r\n"
                    + (ExtraHeaders ?? "")
                    + "Connection: close\r\n\r\n";
                var headBytes = Encoding.ASCII.GetBytes(head);
                stream.Write(headBytes, 0, headBytes.Length);
                stream.Write(payload, 0, payload.Length);
            }
        }

        static string ReadHeaders(NetworkStream stream)
        {
            using (var buffer = new MemoryStream())
            {
                var previous = 0;
                var dashes = 0;
                while (buffer.Length < 8192)
                {
                    var next = stream.ReadByte();
                    if (next < 0)
                    {
                        return null;
                    }

                    buffer.WriteByte((byte)next);
                    if (previous == '\r' && next == '\n')
                    {
                        dashes++;
                        if (dashes == 2)
                        {
                            var text = Encoding.ASCII.GetString(buffer.ToArray());
                            var end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                            return end >= 0 ? text.Substring(0, end) : null;
                        }
                    }
                    else if (next != '\r')
                    {
                        dashes = 0;
                    }

                    previous = next;
                }
            }

            return null;
        }

        static byte[] ReadExact(NetworkStream stream, int length)
        {
            var buffer = new byte[length];
            var read = 0;
            while (read < length)
            {
                var n = stream.Read(buffer, read, length - read);
                if (n <= 0)
                {
                    break;
                }

                read += n;
            }

            return buffer;
        }
    }
}
#endif
