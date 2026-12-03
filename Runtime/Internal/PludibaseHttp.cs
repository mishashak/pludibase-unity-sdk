using System.Text;
using System.Threading.Tasks;
using UnityEngine.Networking;

namespace Pludibase
{
    /// <summary>
    /// pludibase 백엔드로 JSON 요청을 보내는 내부 헬퍼.
    /// UnityWebRequest를 async/await로 감싸(SendWebRequest는 자체로 awaitable이 아니므로 completed 콜백을 TaskCompletionSource로 브리지).
    /// </summary>
    internal static class PludibaseHttp
    {
        internal static Task<string> Get(string path, int? aliasId = null)
        {
            return Send(UnityWebRequest.kHttpVerbGET, path, null, aliasId);
        }

        internal static Task<string> Post(string path, string json, int? aliasId = null)
        {
            return Send(UnityWebRequest.kHttpVerbPOST, path, json, aliasId);
        }

        internal static Task<string> Send(string method, string path, string json)
        {
            return Send(method, path, json, null);
        }

        internal static async Task<string> Send(string method, string path, string json, int? aliasId)
        {
            if (!PludibaseClient.IsConfigured)
            {
                throw new PludibaseException(
                    "PludibaseClient.Configure(apiUrl, accessKey)를 먼저 호출하세요.");
            }

            var url = PludibaseClient.ApiUrl.TrimEnd('/') + path;

            using var req = new UnityWebRequest(url, method);
            if (!string.IsNullOrEmpty(json))
            {
                req.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json));
                req.SetRequestHeader("Content-Type", "application/json");
            }
            req.downloadHandler = new DownloadHandlerBuffer();
            if (!string.IsNullOrEmpty(PludibaseClient.AccessKey))
            {
                req.SetRequestHeader("Authorization", "Bearer " + PludibaseClient.AccessKey);
            }

            var resolvedAlias = aliasId ?? PludibaseClient.CurrentAliasId;
            if (resolvedAlias.HasValue && resolvedAlias.Value > 0)
            {
                req.SetRequestHeader("x-talo-alias", resolvedAlias.Value.ToString());
            }

            var op = req.SendWebRequest();
            var tcs = new TaskCompletionSource<bool>();
            op.completed += _ => tcs.TrySetResult(true);
            await tcs.Task;

            if (req.result != UnityWebRequest.Result.Success)
            {
                var detail = req.downloadHandler != null ? req.downloadHandler.text : "";
                throw new PludibaseException(
                    $"요청 실패 [{req.responseCode}] {path}: {req.error} {detail}", req.responseCode);
            }

            return req.downloadHandler.text;
        }
    }
}
