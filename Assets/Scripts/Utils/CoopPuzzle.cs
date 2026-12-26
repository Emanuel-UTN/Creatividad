using System.Collections.Generic;
using UnityEngine;

public static class CoopPuzzle
{
    private static readonly HashSet<string> claimed = new HashSet<string>();
    private static readonly HashSet<string> pending = new HashSet<string>();
    private static readonly Dictionary<string,Transform> index = new Dictionary<string,Transform>();
    public static void ResetSession() { claimed.Clear(); pending.Clear(); index.Clear(); }
    public static void Register(Transform item) { index[PathOf(item)] = item; }
    public static void IndexScene()
    {
        foreach (var item in Object.FindObjectsByType<PuzzleObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Register(item.transform);
        foreach (var item in Object.FindObjectsByType<LightReceiver>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Register(item.transform);
        foreach (var item in Object.FindObjectsByType<Valve>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Register(item.transform);
        foreach (var item in Object.FindObjectsByType<Door>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Register(item.transform);
        foreach (var item in Object.FindObjectsByType<FirstAidKit>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Register(item.transform);
        foreach (var item in Object.FindObjectsByType<DoorKey>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Register(item.transform);
    }
    private static string PathOf(Transform t)
    {
        Vector3 v=t.position;
        if(t.GetComponent<BioSample>()) return "sample:"+Mathf.RoundToInt(v.x*100)+":"+Mathf.RoundToInt(v.z*100)+":"+t.GetComponent<BioSample>().Kind;
        if(t.GetComponent<DoorKey>()) return "key:"+Mathf.RoundToInt(v.x*100)+":"+Mathf.RoundToInt(v.z*100);
        string path = "";
        while (t != null) { path = "/" + t.name + "#" + Mathf.RoundToInt(t.position.x*10) + "," + Mathf.RoundToInt(t.position.z*10) + path; t = t.parent; }
        return path;
    }
    private static Transform Find(string path)
    {
        index.TryGetValue(path,out var t);
        return t;
    }
    public static void Request(string type, Transform target)
    {
        if (Coop.Frozen) return;
        string data = type + "|" + Coop.Id + "|" + PathOf(target);
        if (!pending.Add(type + "|" + PathOf(target))) return;
        if (Coop.Host) Approve(data); else Coop.SendEvent("puzzle-request|" + data);
    }
    private static void Approve(string data)
    {
        string[] p = data.Split('|');
        if (p.Length != 3) return;
        Transform target = Find(p[2]);
        if (target == null) return;
        if (p[0]=="kit")
        {
            string key = "kit|" + p[2];
            if (claimed.Contains(key)) return;
            if (!int.TryParse(p[1], out int id) || !Coop.TryHeal(id, target.GetComponent<FirstAidKit>()))
            {
                pending.Remove(key);
                Coop.SendEvent("puzzle-retry|" + data);
                return;
            }
            claimed.Add(key);
        }
        if (p[0]=="door" && PlayerController.playerController.KeyCount<=0) {
            pending.Remove("door|"+p[2]);
            Coop.SendEvent("puzzle-retry|"+data);
            return;
        }
        if ((p[0] == "key" || p[0] == "switch" || p[0] == "light") && !claimed.Add(p[0] + "|" + p[2])) return;
        Coop.SendEvent("puzzle-grant|" + data);
        Apply(p);
    }
    private static void Apply(string[] p)
    {
        Transform target = Find(p[2]);
        if (target == null) return;
        bool owner = p[1] == Coop.Id.ToString();
        if (owner) pending.Remove(p[0] + "|" + p[2]);
        if (p[0]=="kit" && target.GetComponent<FirstAidKit>()) Object.Destroy(target.gameObject);
        else if (p[0]=="node") target.GetComponent<TerminalNode>()?.ApplyCoop();
        else if (p[0]=="terminal") target.GetComponent<CentralTerminal>()?.ApplyCoop();
        else if (p[0]=="sample") target.GetComponent<BioSample>()?.ApplyCoop();
        else if (p[0]=="bio") target.GetComponent<BioTerminal>()?.ApplyCoop();
        else if (p[0] == "key") {
            DoorKey key = target.GetComponent<DoorKey>();
            if (key != null) { key.Collect(); }
        } else if (p[0] == "switch") {
            PowerSwitch item = target.GetComponent<PowerSwitch>(); if (item != null) item.ApplyCoop();
        } else if (p[0] == "light") {
            LightReceiver item = target.GetComponent<LightReceiver>(); if (item != null) item.ApplyCoop();
        } else if (p[0] == "valve") {
            Valve item = target.GetComponent<Valve>(); if (item != null) item.ApplyCoop();
        } else if (p[0] == "door") {
            Door door = target.GetComponent<Door>();
            if (door != null) door.ApplyRemoteUnlock(true);
        }
    }
    public static void Receive(string payload)
    {
        if (payload.StartsWith("puzzle-retry|")) {
            var parts=payload.Split('|');
            if(parts.Length==4 && parts[2]==Coop.Id.ToString())pending.Remove(parts[1]+"|"+parts[3]);
            return;
        }
        if (payload.StartsWith("puzzle-request|") && Coop.Host) Approve(payload.Substring(15));
        else if (payload.StartsWith("puzzle-grant|")) {
            string[] p = payload.Substring(13).Split('|');
            if (p.Length == 3) Apply(p);
        }
    }
}
