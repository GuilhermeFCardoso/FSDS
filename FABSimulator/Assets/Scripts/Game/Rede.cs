using System;
using System.Globalization;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;

namespace FABSim.Game
{
    public static class Rede
    {
        public static string Url(FormattableString f) => f.ToString(CultureInfo.InvariantCulture);

        public static Task<string> Texto(UnityWebRequest req, int limite = 10) => Pedir(req, limite, d => d.text);
        public static Task<byte[]> Bytes(string url) => Pedir(UnityWebRequest.Get(url), 15, d => d.data);

        static async Task<T> Pedir<T>(UnityWebRequest req, int limite, Func<DownloadHandler, T> ler) where T : class
        {
            using (req)
            {
                req.timeout = limite;
                req.SetRequestHeader("User-Agent", "FABSimulator/1.0");
                var op = req.SendWebRequest();
                while (!op.isDone) await Task.Yield();
                if (req.result == UnityWebRequest.Result.Success) return ler(req.downloadHandler);
                Debug.LogWarning($"[Rede] {new Uri(req.url).Host}: {req.error}");
                return null;
            }
        }
    }
}
