#if UNITY_EDITOR || UNITY_STANDALONE
using System;
using System.Collections;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Merso.One.Tests
{
    public class TransportTests
    {
        [UnityTest]
        public IEnumerator Send_202_ReturnsTheResultsBody()
        {
            using (var server = new TestIngestServer())
            {
                server.Body = "{\"results\":[{\"event_id\":\"abc\",\"accepted\":true}]}";
                var response = null as TransportResponse;
                yield return Send(server.Url, "game-key", "{\"events\":[]}", 2, result => response = result);

                Assert.IsFalse(response.NetworkError);
                Assert.AreEqual(202, response.HttpStatus);
                StringAssert.Contains("\"results\"", response.Body);
                Assert.AreEqual("/v1/ingest", server.LastPath);
                Assert.AreEqual("game-key", server.LastApiKey);
                StringAssert.Contains("application/json", server.LastContentType);
                Assert.AreEqual("{\"events\":[]}", server.LastBody);
            }
        }

        [UnityTest]
        public IEnumerator Send_400_KeepsTheErrorBody()
        {
            using (var server = new TestIngestServer())
            {
                server.Status = 400;
                server.Body = "{\"error\":{\"code\":\"VALIDATION_FAILED\"}}";
                var response = null as TransportResponse;
                yield return Send(server.Url, "k", "{}", 2, result => response = result);

                Assert.IsFalse(response.NetworkError);
                Assert.AreEqual(400, response.HttpStatus);
                StringAssert.Contains("VALIDATION_FAILED", response.Body);
            }
        }

        [UnityTest]
        public IEnumerator Send_429_ReadsRetryAfterSeconds()
        {
            using (var server = new TestIngestServer())
            {
                server.Status = 429;
                server.ExtraHeaders = "Retry-After: 7\r\n";
                var response = null as TransportResponse;
                yield return Send(server.Url, "k", "{}", 2, result => response = result);

                Assert.IsFalse(response.NetworkError);
                Assert.AreEqual(429, response.HttpStatus);
                Assert.AreEqual(7, response.RetryAfterSec);
            }
        }

        [UnityTest]
        public IEnumerator Send_500_IsAProtocolError()
        {
            using (var server = new TestIngestServer())
            {
                server.Status = 500;
                server.Body = "{\"error\":{\"code\":\"INTERNAL_ERROR\"}}";
                var response = null as TransportResponse;
                yield return Send(server.Url, "k", "{}", 2, result => response = result);

                Assert.IsFalse(response.NetworkError);
                Assert.AreEqual(500, response.HttpStatus);
            }
        }

        [UnityTest]
        public IEnumerator Send_Timeout_IsANetworkErrorAndCallsBackOnce()
        {
            using (var server = new TestIngestServer())
            {
                server.DelayMs = 5000;
                var calls = 0;
                TransportResponse response = null;
                yield return Send(server.Url, "k", "{}", 1, result =>
                {
                    calls++;
                    response = result;
                });

                Assert.AreEqual(1, calls);
                Assert.IsTrue(response.NetworkError);
                Assert.AreEqual(0, response.HttpStatus);
            }
        }

        [UnityTest]
        public IEnumerator Send_ConnectionRefused_IsANetworkError()
        {
            var port = TestIngestServer.ClosedPort();
            TransportResponse response = null;
            yield return Send("http://127.0.0.1:" + port + "/v1/ingest", "k", "{}", 2, result => response = result);

            Assert.IsTrue(response.NetworkError);
            Assert.AreEqual(0, response.HttpStatus);
        }

        [UnityTest]
        public IEnumerator Send_SwallowsCallbackExceptions()
        {
            using (var server = new TestIngestServer())
            {
                LogAssert.Expect(LogType.Exception, new Regex("InvalidOperationException"));
                var done = false;
                MersoTelemetryRunner.Ensure();
                new UnityWebRequestTransport(2).Send(server.Url, "k", "{}", result =>
                {
                    try
                    {
                        throw new InvalidOperationException("boom");
                    }
                    finally
                    {
                        done = true;
                    }
                });
                var deadline = Time.realtimeSinceStartup + 3f;
                while (!done && Time.realtimeSinceStartup < deadline)
                {
                    yield return null;
                }

                Assert.IsTrue(done);
                Assert.IsNotNull(MersoTelemetryRunner.Instance);
            }
        }

        [TearDown]
        public void TearDown()
        {
            MersoTelemetryTesting.Reset();
        }

        static IEnumerator Send(string url, string apiKey, string body, int timeoutSec, Action<TransportResponse> onComplete)
        {
            MersoTelemetryRunner.Ensure();
            var done = false;
            new UnityWebRequestTransport(timeoutSec).Send(url, apiKey, body, result =>
            {
                onComplete(result);
                done = true;
            });

            var deadline = Time.realtimeSinceStartup + timeoutSec + 3f;
            while (!done && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.IsTrue(done, "The transport did not respond.");
        }
    }
}
#endif
