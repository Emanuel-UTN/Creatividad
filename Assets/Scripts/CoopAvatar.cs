using UnityEngine;

public sealed class CoopAvatar : MonoBehaviour
{
    Transform leftArm, rightArm, leftLeg, rightLeg, figure;
    GameObject lamp;
    Light beam;
    Vector3 target;
    float targetYaw, targetPitch, stride, beamBaseIntensity, beamBoostMultiplier = 1f;
    bool down, hidden, receivedPose, receivedVisibility;
    Renderer[] renderers;
    Material suit, dark, visor, glow;

    public static CoopAvatar Create(int id, Light flashlight = null)
    {
        GameObject root = new GameObject("CoopAvatar_" + id);
        CoopAvatar avatar = root.AddComponent<CoopAvatar>();
        avatar.Build(flashlight);
        return avatar;
    }

    Material Material(Color color, float emission = 0f)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Standard");
        Material material = new Material(shader);
        material.color = color;
        if (emission > 0f) { material.EnableKeyword("_EMISSION"); material.SetColor("_EmissionColor", color * emission); }
        return material;
    }

    Transform Part(string name, PrimitiveType type, Transform parent, Vector3 position, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null) Destroy(collider);
        part.GetComponent<Renderer>().sharedMaterial = material;
        return part.transform;
    }

    Transform Limb(string name, Vector3 position, Material material)
    {
        GameObject pivot = new GameObject(name);
        pivot.transform.SetParent(figure, false);
        pivot.transform.localPosition = position;
        Part(name + "Mesh", PrimitiveType.Capsule, pivot.transform, new Vector3(0f, -0.27f, 0f), new Vector3(0.19f, 0.28f, 0.19f), material);
        return pivot.transform;
    }

    void Build(Light flashlight)
    {

        suit = Material(new Color(0.88f, 0.86f, 0.80f));
        dark = Material(new Color(0.06f, 0.045f, 0.04f));
        visor = Material(new Color(0.58f, 0.39f, 0.35f));
        glow = Material(new Color(1f, 0.87f, 0.65f), 1f);
        figure = new GameObject("Figure").transform;
        figure.SetParent(transform, false);
        // The network position is the center of the 2-unit CharacterController.
        figure.localPosition = new Vector3(0f, -1f, 0f);
        Part("Body", PrimitiveType.Sphere, figure, new Vector3(0, .72f, 0), new Vector3(.74f, .91f, .53f), suit);
        Part("Head", PrimitiveType.Sphere, figure, new Vector3(0, 1.33f, .02f), new Vector3(.78f, .67f, .62f), suit);
        for (int sign = -1; sign <= 1; sign += 2)
        {
            var ear = Part("Ear", PrimitiveType.Sphere, figure, new Vector3(sign*.42f, 1.57f, 0), new Vector3(.34f,.23f,.18f), suit);
            ear.localRotation = Quaternion.Euler(0, 0, -sign*28);
            var inner = Part("InnerEar", PrimitiveType.Sphere, figure, new Vector3(sign*.43f, 1.57f, .085f), new Vector3(.24f,.13f,.035f), visor);
            inner.localRotation = Quaternion.Euler(0, 0, -sign*28);
            var horn = Part("Horn", PrimitiveType.Capsule, figure, new Vector3(sign*.22f, 1.75f, -.02f), new Vector3(.09f,.19f,.09f), visor);
            horn.localRotation = Quaternion.Euler(0, 0, -sign*16);
            Part("Eye", PrimitiveType.Sphere, figure, new Vector3(sign*.17f, 1.37f, .303f), new Vector3(.17f,.18f,.09f), dark);
            Part("EyeShine", PrimitiveType.Sphere, figure, new Vector3(sign*.15f, 1.41f, .347f), new Vector3(.035f,.035f,.018f), glow);
            Part("Cheek", PrimitiveType.Sphere, figure, new Vector3(sign*.10f, 1.19f, .32f), new Vector3(.24f,.14f,.13f), suit);
        }
        Part("Nose", PrimitiveType.Sphere, figure, new Vector3(0, 1.23f, .405f), new Vector3(.10f,.065f,.045f), visor);
        var tail = Part("Tail", PrimitiveType.Capsule, figure, new Vector3(.35f,.34f,-.36f), new Vector3(.23f,.35f,.23f), suit);
        tail.localRotation = Quaternion.Euler(55,0,-45);
        lamp = Part("Lamp", PrimitiveType.Sphere, figure, new Vector3(.26f,.79f,.30f), new Vector3(.09f,.09f,.09f), glow).gameObject;
        lamp.SetActive(false);
        if (flashlight != null)
        {
            var beamObject = new GameObject("FlashlightBeam");
            beamObject.transform.SetParent(transform, false);
            beamObject.transform.localPosition = new Vector3(.26f, .34f, .38f);
            beam = beamObject.AddComponent<Light>();
            beam.enabled = false;
            beam.type = LightType.Spot;
            beam.lightUnit = flashlight.lightUnit;
            beam.enableSpotReflector = flashlight.enableSpotReflector;
            beam.color = flashlight.color;
            var controller = flashlight.GetComponentInParent<PlayerFlashlightController>();
            beamBaseIntensity = controller != null ? controller.BaseLightIntensity : flashlight.intensity;
            beamBoostMultiplier = controller != null ? controller.BoostedIntensityMultiplier : 1f;
            beam.intensity = beamBaseIntensity;
            beam.cookie = flashlight.cookie;
            beam.range = flashlight.range;
            beam.spotAngle = flashlight.spotAngle;
            beam.innerSpotAngle = flashlight.innerSpotAngle;
            beam.cullingMask = flashlight.cullingMask;
            beam.renderingLayerMask = flashlight.renderingLayerMask;
            beam.shadows = CoopGraphics.Lightweight ? LightShadows.None : LightShadows.Hard;
        }
        leftArm = Limb("LeftArm", new Vector3(-.40f, 1.04f, 0), suit);
        rightArm = Limb("RightArm", new Vector3(.40f, 1.04f, 0), suit);
        leftLeg = Limb("LeftLeg", new Vector3(-.20f, .54f, 0), suit);
        rightLeg = Limb("RightLeg", new Vector3(.20f, .54f, 0), suit);
        renderers = GetComponentsInChildren<Renderer>(true);
        target = transform.position;
    }

    public void Pose(Vector3 position, float yaw, bool lightOn, bool down, bool hidden, float pitch = 0f, bool boosted = false)
    {
        if (!receivedPose || this.hidden != hidden || (position - transform.position).sqrMagnitude > 16f)
            transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        receivedPose = true;
        target = position;
        targetYaw = yaw;
        targetPitch = pitch;
        this.down = down;
        if (!receivedVisibility || this.hidden != hidden)
        {
            foreach (Renderer r in renderers) if (r != null) r.enabled = !hidden;
            receivedVisibility = true;
        }
        this.hidden = hidden;
        lamp.SetActive(lightOn && !down && !hidden);
        if (beam != null)
        {
            beam.enabled = lamp.activeSelf;
            beam.intensity = beamBaseIntensity * (boosted ? beamBoostMultiplier : 1f);
        }
    }

    void Update()
    {
        if (!receivedPose) return;
        float distance = Vector3.Distance(transform.position, target);
        float blend = 1f - Mathf.Exp(-12f * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, target, blend);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, targetYaw, 0), blend);
        if (beam != null)
            beam.transform.localRotation = Quaternion.Slerp(beam.transform.localRotation, Quaternion.Euler(targetPitch, 0f, 0f), blend);
        stride += Time.deltaTime * Mathf.Clamp(distance * 22f, 0f, 10f);
        float swing = Mathf.Sin(stride) * Mathf.Clamp01(distance * 5f) * 35f;
        leftArm.localRotation = Quaternion.Euler(swing, 0, 0);
        rightArm.localRotation = Quaternion.Euler(-swing, 0, 0);
        leftLeg.localRotation = Quaternion.Euler(-swing, 0, 0);
        rightLeg.localRotation = Quaternion.Euler(swing, 0, 0);
        figure.localRotation = Quaternion.Slerp(figure.localRotation, Quaternion.Euler(down ? 80f : 0f, 0, 0), blend);
        figure.localPosition = Vector3.Lerp(figure.localPosition, down ? new Vector3(0, -0.8f, 0) : new Vector3(0, -1f, 0), blend);
    }

    void OnDestroy()
    {
        Destroy(suit); Destroy(dark); Destroy(visor); Destroy(glow);
    }
}
