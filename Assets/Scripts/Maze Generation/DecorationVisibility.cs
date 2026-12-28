using System.Collections.Generic;
using UnityEngine;

// Only explicitly marked decorative renderers are affected. Structural and interactive geometry stays visible.
public sealed class DecorationVisibility : MonoBehaviour
{
    private const float HideDistance = 40f;
    private const float ShowDistance = 36f;
    private const float AlwaysVisibleDistance = 7f;
    private const int MinimumObjectsPerFrame = 6;
    private const int MaximumObjectsPerFrame = 96;
    private const float TargetRefreshSeconds = .6f;
    private const double MaxCullingSecondsPerFrame = .0015;
    private const int LightsPerFrame = 3;
    private const float LightHideMargin = 50f;
    private const float LightShowMargin = 45f;
    private const float WallMargin = .08f;
    private readonly List<Entry> entries = new List<Entry>();
    private readonly HashSet<Collider> walls = new HashSet<Collider>();
    private readonly HashSet<Renderer> registeredRenderers = new HashSet<Renderer>();
    private readonly List<LightEntry> lights = new List<LightEntry>();
    private readonly HashSet<Light> registeredLights = new HashSet<Light>();
    private readonly RaycastHit[] hits = new RaycastHit[64];
    private readonly Plane[] frustumPlanes = new Plane[6];
    private int nextEntry;
    private int nextLight;
    private int hiddenRenderers;
    public int HiddenRendererCount => hiddenRenderers;
    private Camera currentCamera;
    private float nextCameraCheck;

    private sealed class Entry
    {
        public Renderer[] renderers;
        public bool[] originalForceOff;
        public bool hidden;
        public int hiddenRendererCount;
    }

    private sealed class LightEntry
    {
        public Light light;
        public int originalMask;
        public bool hidden;
    }

    public void ResetEntries()
    {
        RestoreAll();
        entries.Clear(); walls.Clear(); registeredRenderers.Clear(); lights.Clear(); registeredLights.Clear(); nextEntry = 0; nextLight = 0; hiddenRenderers = 0;
        var grid = MazeController.Grid;
        if (grid == null) return;
        foreach (MazeCell cell in grid)
        {
            if (!cell) continue;
            AddWall(cell.wallNorth); AddWall(cell.wallSouth);
            AddWall(cell.wallEast); AddWall(cell.wallWest);
        }
    }

    private void AddWall(GameObject wall)
    {
        if (!wall) return;
        foreach (var box in wall.GetComponentsInChildren<BoxCollider>(true))
            if (box && !box.isTrigger) walls.Add(box);
    }

    public void Register(GameObject obj)
    {
        if (!obj) return;
        var found = obj.GetComponentsInChildren<Renderer>(true);
        var unique = new List<Renderer>(found.Length);
        foreach (var renderer in found)
            if (renderer && registeredRenderers.Add(renderer)) unique.Add(renderer);
        if (unique.Count == 0) return;
        var renderers = unique.ToArray();
        var original = new bool[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) original[i] = renderers[i].forceRenderingOff;
        entries.Add(new Entry { renderers = renderers, originalForceOff = original });
    }

    public void RegisterLight(Light light)
    {
        if (!light || (light.type != LightType.Point && light.type != LightType.Spot) || !registeredLights.Add(light)) return;
        lights.Add(new LightEntry { light = light, originalMask = light.cullingMask });
    }

    private void Update()
    {
        if (entries.Count == 0 && lights.Count == 0) return;
        if (!currentCamera || !currentCamera.isActiveAndEnabled || Time.unscaledTime >= nextCameraCheck)
        {
            currentCamera = Camera.main;
            nextCameraCheck = Time.unscaledTime + .25f;
        }
        if (!currentCamera) { RestoreAll(); return; }
        GeometryUtility.CalculateFrustumPlanes(currentCamera, frustumPlanes);
        int budget = Mathf.CeilToInt(entries.Count * Time.unscaledDeltaTime / TargetRefreshSeconds);
        int count = Mathf.Min(entries.Count, Mathf.Clamp(budget, MinimumObjectsPerFrame, MaximumObjectsPerFrame));
        double deadline = Time.realtimeSinceStartupAsDouble + MaxCullingSecondsPerFrame;
        Vector3 origin = currentCamera.transform.position;
        for (int i = 0; i < count; i++)
        {
            if (nextEntry >= entries.Count) nextEntry = 0;
            Process(entries[nextEntry++], origin);
            // Avoid letting visibility checks take over a slow computer's frame.
            if (i + 1 >= MinimumObjectsPerFrame && Time.realtimeSinceStartupAsDouble >= deadline) break;
        }
        int lightCount = Mathf.Min(LightsPerFrame, lights.Count);
        for (int i = 0; i < lightCount; i++)
        {
            if (nextLight >= lights.Count) nextLight = 0;
            ProcessLight(lights[nextLight++], currentCamera.transform.position);
        }
    }

    private void ProcessLight(LightEntry entry, Vector3 origin)
    {
        Light light = entry.light;
        if (!light) return;
        // Respect other systems that change the mask while the light is hidden.
        if (entry.hidden && light.cullingMask != 0) entry.originalMask = light.cullingMask;
        float range = Mathf.Max(0f, light.range);
        float margin = entry.hidden ? LightShowMargin : LightHideMargin;
        bool hidden = (light.transform.position - origin).sqrMagnitude > (margin + range) * (margin + range);
        if (!hidden && light.enabled && range > 0f)
        {
            // Hide only if one solid wall covers the entire possible influence volume.
            var influence = new Bounds(light.transform.position, Vector3.one * (range * 2f));
            if (influence.SqrDistance(origin) > AlwaysVisibleDistance * AlwaysVisibleDistance)
                hidden = FullyBehindSameWall(origin, influence);
        }
        if (hidden)
        {
            if (!entry.hidden) entry.originalMask = light.cullingMask;
            entry.hidden = true;
            light.cullingMask = 0;
        }
        else RestoreLight(entry);
    }

    private static void RestoreLight(LightEntry entry)
    {
        if (!entry.hidden) return;
        if (entry.light && entry.light.cullingMask == 0) entry.light.cullingMask = entry.originalMask;
        entry.hidden = false;
    }

    private void Process(Entry entry, Vector3 origin)
    {
        Bounds bounds = default;
        bool hasBounds = false;
        foreach (Renderer r in entry.renderers)
        {
            if (!r || !r.enabled || !r.gameObject.activeInHierarchy) continue;
            if (!hasBounds) { bounds = r.bounds; hasBounds = true; }
            else bounds.Encapsulate(r.bounds);
        }
        if (!hasBounds) { SetHidden(entry, false); return; }
        // Unity already excludes off-screen geometry. Restore it so turning the camera does not
        // retain a stale occlusion result, and avoid unnecessary physics queries.
        if (!GeometryUtility.TestPlanesAABB(frustumPlanes, bounds))
        {
            SetHidden(entry, false);
            return;
        }
        float distance = bounds.SqrDistance(origin);
        float limit = entry.hidden ? ShowDistance : HideDistance;
        bool hidden = distance > limit * limit;
        if (!hidden && distance > AlwaysVisibleDistance * AlwaysVisibleDistance)
            hidden = FullyBehindSameWall(origin, bounds);
        SetHidden(entry, hidden);
    }

    private bool FullyBehindSameWall(Vector3 origin, Bounds bounds)
    {
        Vector3 toCenter = bounds.center - origin;
        float centerDistance = toCenter.magnitude;
        if (centerDistance <= WallMargin) return false;
        Ray centerRay = new Ray(origin, toCenter / centerDistance);
        int count = Physics.RaycastNonAlloc(centerRay, hits, centerDistance - WallMargin, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == hits.Length) return false;
        for (int i = 0; i < count; i++)
        {
            Collider candidate = hits[i].collider;
            if (!candidate || !candidate.enabled || !candidate.gameObject.activeInHierarchy || !walls.Contains(candidate)) continue;
            bool covers = true;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 point = bounds.center + Vector3.Scale(bounds.extents, new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1));
                Vector3 rayVector = point - origin;
                float length = rayVector.magnitude;
                if (length <= WallMargin || !candidate.Raycast(new Ray(origin, rayVector / length), out RaycastHit hit, length - WallMargin)) { covers = false; break; }
            }
            if (covers) return true;
        }
        return false;
    }

    private void SetHidden(Entry entry, bool hidden)
    {
        if (entry.hidden == hidden) return;
        entry.hidden = hidden;
        if (!hidden)
        {
            hiddenRenderers = Mathf.Max(0, hiddenRenderers - entry.hiddenRendererCount);
            entry.hiddenRendererCount = 0;
        }
        for (int i = 0; i < entry.renderers.Length; i++)
        {
            if (!entry.renderers[i]) continue;
            entry.renderers[i].forceRenderingOff = hidden || entry.originalForceOff[i];
            if (hidden && !entry.originalForceOff[i]) entry.hiddenRendererCount++;
        }
        if (hidden) hiddenRenderers += entry.hiddenRendererCount;
    }

    private void RestoreAll()
    {
        foreach (Entry entry in entries) SetHidden(entry, false);
        foreach (LightEntry entry in lights) RestoreLight(entry);
    }
    private void OnDisable() { RestoreAll(); currentCamera = null; }
}
