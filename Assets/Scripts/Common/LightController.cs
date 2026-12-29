
using UnityEngine;

[RequireComponent(typeof(Light))]
public class LightController : MonoBehaviour
{
    [SerializeField]
    private new Light light;

    [Header("Referencias")]
    public MeshRenderer lightMesh; // Optional: Assign a mesh renderer to visually represent the light
    public Material onMaterial; // Material when light is on
    public Material offMaterial; // Material when light is off

    [Header("Flicker Settings")]
    public bool enableFlicker = true;
    public float flickerIntensityRange = 0.25f; // Range for intensity variation during flicker

    float originalIntensity;

    static readonly System.Random noise = new System.Random();
    static float Range(float a,float b) => a+(float)noise.NextDouble()*(b-a);
    bool powered, distant, flickering;
    float nextPulse, nextBurst, burstEnd, nextToggle;
    LightShadows originalShadows;

    void Awake()
    {
        if (!light) light = GetComponent<Light>();
        originalIntensity = light.intensity;
        originalShadows = light.shadows;
        powered = light.enabled;
        ApplyPower();
    }

    public void SetDistance(Vector3 cameraPosition)
    {
        float distance = (transform.position - cameraPosition).sqrMagnitude;
        float cutoff = light.range + (distant ? 24f : 30f);
        bool far = distance > cutoff * cutoff;
        if (far != distant)
        {
            distant = far;
            ApplyPower();
        }
        if (originalShadows != LightShadows.None)
        {
            float threshold = light.shadows == LightShadows.None ? 12f : 16f;
            var shadows = CoopGraphics.Lightweight || distance > threshold * threshold
                ? LightShadows.None : originalShadows;
            if (light.shadows != shadows) light.shadows = shadows;
        }
    }

    public void SetLightState(bool value)
    {
        powered = value;
        ApplyPower();
    }

    void ApplyPower()
    {
        flickering = false;
        nextBurst = Time.time + Range(3f, 10f);
        nextPulse = Time.time + Range(0f, .1f);
        light.intensity = originalIntensity;
        Display(powered);
    }

    void Display(bool on)
    {
        light.enabled = on && !distant;
        if (lightMesh) lightMesh.sharedMaterial = on ? onMaterial : offMaterial;
    }

    void Update()
    {
        if (!powered || distant || !enableFlicker) return;
        float now = Time.time;
        if (now >= nextBurst)
        {
            flickering = true;
            burstEnd = now + Range(.5f, 1.25f);
            nextBurst = now + Range(3f, 10f);
            nextToggle = now;
        }
        if (flickering && now >= burstEnd)
        {
            flickering = false;
            Display(true);
        }
        else if (flickering && now >= nextToggle)
        {
            Display(!light.enabled);
            nextToggle = now + Range(.05f, .15f);
        }
        if (light.enabled && now >= nextPulse)
        {
            nextPulse = now + .1f;
            light.intensity = originalIntensity + Range(-flickerIntensityRange, flickerIntensityRange);
        }
    }
}
