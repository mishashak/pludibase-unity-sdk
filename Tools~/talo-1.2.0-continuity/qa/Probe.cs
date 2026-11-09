using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using TaloGameServices;

// Local adapters for the isolated test project. The HTTP transport and JSON
// serializer are Unity's; BaseAPI and ContinuityManager come from the SDK.
namespace TaloGameServices
{
    public static class Application { public static string persistentDataPath => Path.GetFullPath("TestQueue"); }
    public class Settings
    {
        public string apiUrl, accessKey = "fixture-key";
        public bool verificationEnabled, logRequests = true, offlineMode, compressRequests, logResponses = true, continuityEnabled = true;
    }
    public class Identity { public string id; }
    public class Session { public string GetSessionToken() => null; }
    public class Auth
    {
        public Session SessionManager = new();
        public Task Refresh() => throw new NotSupportedException();
    }
    public class Crypto
    {
        public string ReadFileContent(string path) => File.ReadAllText(path);
        public void WriteFileContent(string path, string content) => File.WriteAllText(path, content);
    }
    public static class CryptoManager { public static string CreateRequestSignature(string body) => throw new NotSupportedException(); }
    public enum HealthCheckStatus { OK, FAILED }
    public class Health
    {
        public Task<bool> Ping() => Task.FromResult(true);
        public HealthCheckStatus GetLastStatus() => HealthCheckStatus.OK;
    }
    public static class RequestMock { public static string HandleCall(Uri uri, string method) => throw new NotSupportedException(); }
    public static class Talo
    {
        public static bool TestMode => false;
        public static Settings Settings = new();
        public static Identity CurrentPlayer = new(), CurrentAlias = new();
        public static Auth PlayerAuth = new();
        public static Health HealthCheck = new();
        public static Crypto Crypto = new();
        public static ContinuityManager Continuity;
    }
    public class EventsProbe : BaseAPI
    {
        public EventsProbe() : base("v1/events") {}
        public Task<string> Post(string body) => Call(GetUri(), "POST", body);
    }
}

public static class Probe
{
    static void Require(bool ok, string message) { if (!ok) throw new Exception(message); }

    public static async void Run()
    {
        try
        {
            Directory.CreateDirectory(TaloGameServices.Application.persistentDataPath);
            var portProbe = new TcpListener(IPAddress.Loopback, 0);
            portProbe.Start();
            int port = ((IPEndPoint)portProbe.LocalEndpoint).Port;
            portProbe.Stop();
            Talo.Settings.apiUrl = $"http://127.0.0.1:{port}";
            var listener = new HttpListener();
            listener.Prefixes.Add(Talo.Settings.apiUrl + "/");
            bool fixedVersion = Environment.GetCommandLineArgs().Contains("-expectFixed");
            try
            {
                foreach (bool reopen in new[] { false, true })
                {
                    Talo.Continuity = new ContinuityManager();
                    Require(!Talo.Continuity.HasRequests(), "Starting queue must be empty");
                    Talo.CurrentPlayer.id = "original-player";
                    Talo.CurrentAlias.id = "17";
                    var body = "{\"events\":[{\"name\":\"tutorial_step\",\"timestamp\":1794204500123}]}";
                    var start = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    try { await new EventsProbe().Post(body); throw new Exception("Expected connection failure"); }
                    catch (RequestException ex) { Require(ex.responseCode == 0, "Expected HTTP status 0"); }
                    Require(Talo.Continuity.HasRequests(), "Failed request was not queued");
                    if (reopen) Talo.Continuity = new ContinuityManager();
                    var end = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
                    Talo.CurrentPlayer.id = "other-player";
                    Talo.CurrentAlias.id = "18";
                    listener.Start();
                    var receive = listener.GetContextAsync();
                    var replay = Talo.Continuity.ProcessRequests();
                    Require(await Task.WhenAny(receive, Task.Delay(10000)) == receive, "No HTTP replay");
                    var ctx = await receive;
                    var req = ctx.Request;
                    string received;
                    using (var reader = new StreamReader(req.InputStream)) received = await reader.ReadToEndAsync();
                    Require(req.Url.AbsolutePath == "/v1/events" && req.HttpMethod == "POST" && received == body, "Event changed");
                    var h = req.Headers;
                    Require(h["Authorization"] == "Bearer fixture-key", "Missing replay authorization");
                    Require(long.TryParse(h["X-Talo-Continuity-Timestamp"], out var ts) && ts >= start && ts <= end, "Incorrect replay timestamp");
                    bool json = req.ContentType == "application/json";
                    int status = json ? 200 : 400;
                    ctx.Response.StatusCode = status;
                    var bytes = Encoding.UTF8.GetBytes(json ? "{}" : "{\"errors\":{\"events\":[\"expected array\"]}}");
                    ctx.Response.ContentLength64 = bytes.Length;
                    ctx.Response.OutputStream.Write(bytes, 0, bytes.Length);
                    ctx.Response.Close();
                    try { await replay; Require(fixedVersion, "Expected original replay rejection"); }
                    catch (ContinuityReplayException ex) { Require(!fixedVersion && ((RequestException)ex.Exceptions.Single()).responseCode == 400, "Unexpected replay rejection"); }
                    Require(json == fixedVersion, "Unexpected content type");
                    Require(h["X-Talo-Player"] == (fixedVersion ? "original-player" : null) &&
                            h["X-Talo-Alias"] == (fixedVersion ? "17" : null) &&
                            h["X-Talo-Dev-Build"] == (fixedVersion ? "1" : null), "Incorrect ownership or dev flag");
                    Require(!new ContinuityManager().HasRequests(), "Persisted queue not drained");
                    await Talo.Continuity.ProcessRequests();
                    listener.Stop();
                    Debug.Log($"PROBE PASS reopen={reopen} status={status} originalPlayer={h["X-Talo-Player"]} dev={h["X-Talo-Dev-Build"]} queue=empty");
                }
            }
            finally { listener.Close(); }
            EditorApplication.Exit(0);
        }
        catch (Exception error) { Debug.LogException(error); EditorApplication.Exit(1); }
    }
}

