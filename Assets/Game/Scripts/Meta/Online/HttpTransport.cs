using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine.Networking;

namespace DodgeCounter.Meta
{
    public struct HttpReply
    {
        /// <summary>0 = no answer from the server.</summary>
        public int status;
        public string body;
        public bool Ok => status >= 200 && status < 300;
    }

    /// <summary>One web request. Tests put a fake server behind this.</summary>
    public interface IHttpTransport
    {
        void Send(string method, string url, Dictionary<string, string> headers, string json, Action<HttpReply> done);
    }

    public sealed class UnityHttpTransport : IHttpTransport
    {
        private const int TimeoutSeconds = 15;

        public void Send(string method, string url, Dictionary<string, string> headers, string json, Action<HttpReply> done)
        {
            var request = new UnityWebRequest(url, method) { downloadHandler = new DownloadHandlerBuffer(), timeout = TimeoutSeconds, redirectLimit = 0 };
            if (json != null) request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)) { contentType = "application/json" };
            foreach (var h in headers) request.SetRequestHeader(h.Key, h.Value);
            request.SendWebRequest().completed += _ =>
            {
                bool answered = request.result == UnityWebRequest.Result.Success || request.result == UnityWebRequest.Result.ProtocolError;
                var reply = new HttpReply { status = answered ? (int)request.responseCode : 0, body = request.downloadHandler.text ?? "" };
                request.Dispose();
                done(reply);
            };
        }
    }
}
