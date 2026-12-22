using System;
using System.Collections;
using System.Text;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;

public sealed partial class Coop
{
    [Serializable] sealed class Invitation
    {
        public string action, code, owner, link, key;
    }
    static string directory;
    static Invitation current;
    static int generation;
    static bool resolving;
    public static string RoomCode => current?.code;
    public static string InviteStatus { get; private set; }

    static UnityWebRequest Request(Invitation invite)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonUtility.ToJson(invite));
        var request = new UnityWebRequest(directory, "POST");
        request.uploadHandler = new UploadHandlerRaw(bytes);
        request.downloadHandler = new DownloadHandlerBuffer();
        request.SetRequestHeader("Content-Type","text/plain");
        request.timeout = 8;
        return request;
    }

    static Invitation ReadReply(UnityWebRequest request)
    {
        if (request.result != UnityWebRequest.Result.Success) return null;
        try { return JsonUtility.FromJson<Invitation>(request.downloadHandler.text); }
        catch (ArgumentException) { return null; }
    }

    static void ForgetCode()
    {
        generation++;
        resolving = false;
        InviteStatus = "";
        if (current == null) return;
        var request = Request(new Invitation {action="close",code=current.code,owner=current.owner});
        current = null;
        request.SendWebRequest().completed += _ => request.Dispose();
    }

#if !UNITY_WEBGL || UNITY_EDITOR
    IEnumerator PublishCode(int session)
    {
        InviteStatus = "Preparando invitación…";
        while (session == generation && string.IsNullOrEmpty(CoopTunnel.Link) && CoopTunnel.Error == null)
            yield return null;
        while (session == generation && Host && !Active && !string.IsNullOrEmpty(CoopTunnel.Link))
        {
            if (string.IsNullOrEmpty(directory))
            {
                InviteStatus = "Servicio de códigos pendiente de activación.";
                yield break;
            }
            using (var request = Request(new Invitation {action="create",link=CoopTunnel.Link,key=CoopTunnel.Key}))
            {
                yield return request.SendWebRequest();
                if (session != generation) yield break;
                var result = ReadReply(request);
                if (!string.IsNullOrEmpty(result?.code))
                {
                    current = result;
                    InviteStatus = "";
                }
                else
                {
                    current = null;
                    InviteStatus = "Reintentando en 15 segundos…";
                }
            }
            yield return new WaitForSecondsRealtime(current == null ? 15 : 840);
        }
    }
#endif

    public static void JoinCode(string input)
    {
        if (resolving || self.checkingVersion || Connected) return;
        string code = input.Trim().Replace("-", "").Replace(" ", "").ToUpperInvariant();
        if (!Regex.IsMatch(code, "^[A-HJ-NP-Z2-9]{9}$"))
        {
            Status = "Ingresá las 9 letras y números de la invitación.";
            return;
        }
        Open(false, "#" + code);
    }

    IEnumerator ResolveCode(string code, int session)
    {
        if (string.IsNullOrEmpty(directory)) { Status = "Servicio de códigos no disponible."; yield break; }
        resolving = true;
        Status = "Buscando sala…";
        using (var request = Request(new Invitation {action="join",code=code}))
        {
            yield return request.SendWebRequest();
            if (session != generation) yield break;
            resolving = false;
            var result = ReadReply(request);
            if (result == null || !Regex.IsMatch(result.link ?? "", @"^https://[a-z0-9-]+\.trycloudflare\.com$") ||
                !Regex.IsMatch(result.key ?? "", @"^[A-Za-z0-9_-]{24}$"))
            {
                Status = request.responseCode == 404 ? "Código incorrecto o vencido." : "No pudimos buscar la sala. Volvé a intentar.";
                yield break;
            }
            OpenConnection(false,"wss://" + result.link.Substring(8) + "|" + result.key);
        }
    }
}
