using UnityEngine;

public sealed class CoopAvatar : MonoBehaviour
{
    Transform leftArm, rightArm, leftLeg, rightLeg, figure;
    GameObject lamp;
    Vector3 target;
    float targetYaw, stride;
    bool down, hidden;
    Renderer[] renderers;
    Material suit, dark, visor, glow;

    public static CoopAvatar Create(int id)
    {
        GameObject root = new GameObject("CoopAvatar_" + id);
        CoopAvatar avatar = root.AddComponent<CoopAvatar>();
        avatar.Build(id);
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

    void Build(int id)
    {
        Color[] colors = { new Color(0.85f, 0.48f, 0.18f), new Color(0.2f, 0.55f, 0.72f), new Color(0.55f, 0.43f, 0.7f), new Color(0.4f, 0.65f, 0.38f) };
        suit = Material(colors[(id & int.MaxValue) % colors.Length]);
        dark = Material(new Color(0.12f, 0.15f, 0.18f));
        visor = Material(new Color(0.1f, 0.3f, 0.37f));
        glow = Material(new Color(1f, 0.85f, 0.5f), 2f);
        figure = new GameObject("Figure").transform;
        figure.SetParent(transform, false);
        Part("Body", PrimitiveType.Capsule, figure, new Vector3(0, 1.05f, 0), new Vector3(0.58f, 0.43f, 0.38f), suit);
        Part("Helmet", PrimitiveType.Sphere, figure, new Vector3(0, 1.65f, 0), new Vector3(0.54f, 0.52f, 0.5f), suit);
        Part("Visor", PrimitiveType.Sphere, figure, new Vector3(0, 1.65f, 0.21f), new Vector3(0.39f, 0.24f, 0.12f), visor);
        lamp = Part("Lamp", PrimitiveType.Sphere, figure, new Vector3(0, 1.92f, 0.17f), new Vector3(0.14f, 0.1f, 0.12f), glow).gameObject;
        leftArm = Limb("LeftArm", new Vector3(-0.37f, 1.3f, 0), suit);
        rightArm = Limb("RightArm", new Vector3(0.37f, 1.3f, 0), suit);
        leftLeg = Limb("LeftLeg", new Vector3(-0.16f, 0.65f, 0), dark);
        rightLeg = Limb("RightLeg", new Vector3(0.16f, 0.65f, 0), dark);
        renderers = GetComponentsInChildren<Renderer>();
        target = transform.position;
    }

    public void Pose(Vector3 position, float yaw, bool lightOn, bool down, bool hidden)
    {
        target = position;
        targetYaw = yaw;
        this.down = down;
        this.hidden = hidden;
        lamp.SetActive(lightOn);
    }

    void Update()
    {
        float distance = Vector3.Distance(transform.position, target);
        float blend = 1f - Mathf.Exp(-12f * Time.deltaTime);
        transform.position = Vector3.Lerp(transform.position, target, blend);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.Euler(0, targetYaw, 0), blend);
        stride += Time.deltaTime * Mathf.Clamp(distance * 22f, 0f, 10f);
        float swing = Mathf.Sin(stride) * Mathf.Clamp01(distance * 5f) * 35f;
        leftArm.localRotation = Quaternion.Euler(swing, 0, 0);
        rightArm.localRotation = Quaternion.Euler(-swing, 0, 0);
        leftLeg.localRotation = Quaternion.Euler(-swing, 0, 0);
        rightLeg.localRotation = Quaternion.Euler(swing, 0, 0);
        figure.localRotation = Quaternion.Slerp(figure.localRotation, Quaternion.Euler(down ? 80f : 0f, 0, 0), blend);
        figure.localPosition = Vector3.Lerp(figure.localPosition, down ? new Vector3(0, 0.2f, 0) : Vector3.zero, blend);
        foreach (Renderer r in renderers) if (r != null) r.enabled = !hidden;
    }

    void OnDestroy()
    {
        Destroy(suit); Destroy(dark); Destroy(visor); Destroy(glow);
    }
}
