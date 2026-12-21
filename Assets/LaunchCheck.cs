using UnityEngine;

// One-scene smoke check for mobile rendering, input and frame updates.
[RequireComponent(typeof(Camera))]
public sealed class LaunchCheck : MonoBehaviour
{
    [SerializeField] Material surface = null;
    Transform rotor;
    Material navy, teal, gold;
    bool reversed;
    GUIStyle heading, detail;

    void Awake()
    {
        Application.targetFrameRate = 60;
        var cam = GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color32(11, 17, 36, 255);
        cam.orthographic = true;
        cam.orthographicSize = 3.6f;
        transform.position = new Vector3(0, 3, -10);
        transform.LookAt(Vector3.zero);
        navy = Tint(new Color32(42, 65, 106, 255));
        teal = Tint(new Color32(39, 229, 201, 255));
        gold = Tint(new Color32(255, 171, 57, 255));
        rotor = new GameObject("Orbit").transform;
        Part(PrimitiveType.Cylinder, navy, new Vector3(0,-1.38f,0), new Vector3(4,.14f,4));
        Part(PrimitiveType.Cylinder, teal, new Vector3(0,-1.22f,0), new Vector3(3.7f,.025f,3.7f));
        Part(PrimitiveType.Cylinder, navy, new Vector3(0,-1.13f,0), new Vector3(3.6f,.07f,3.6f));
        Part(PrimitiveType.Sphere, gold, Vector3.zero, Vector3.one * .87f);
        for (int i = 0; i < 12; i++)
        {
            Quaternion pose = Quaternion.Euler(0, i * 30, 0);
            var piece = Part(PrimitiveType.Cube, i==0 ? gold : teal,
                pose * Vector3.forward * 1.35f, new Vector3(.36f,.36f,.36f));
            piece.localRotation = pose * Quaternion.Euler(35,0,45);
        }
    }

    Material Tint(Color color) => new Material(surface) { color = color };

    Transform Part(PrimitiveType type, Material material, Vector3 position, Vector3 size)
    {
        var part = GameObject.CreatePrimitive(type);
        part.transform.SetParent(rotor, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        part.GetComponent<MeshRenderer>().sharedMaterial = material;
        return part.transform;
    }

    void Update()
    {
        if (Input.touchCount > 0 ? Input.GetTouch(0).phase == TouchPhase.Began : Input.GetMouseButtonDown(0))
            reversed = !reversed;
        rotor.Rotate(0, (reversed ? -48f : 48f) * Time.deltaTime, 0);
    }

    void OnGUI()
    {
        if (heading == null)
        {
            heading = new GUIStyle(GUI.skin.label) {alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold};
            detail = new GUIStyle(GUI.skin.label) {alignment = TextAnchor.MiddleCenter};
            heading.normal.textColor = Color.white;
            detail.normal.textColor = new Color32(139,228,222,255);
        }
        var area = Screen.safeArea;
        float h = area.height;
        float y = Screen.height - area.yMax;
        heading.fontSize = Mathf.RoundToInt(h * .055f);
        detail.fontSize = Mathf.RoundToInt(h * .036f);
        GUI.Label(new Rect(area.x,y+.065f*h,area.width,h*.1f), "UNITY GAMES", heading);
        GUI.Label(new Rect(area.x,y+.82f*h,area.width,h*.09f), "Tap to reverse the orbit", detail);
        GUI.Label(new Rect(area.x,y+.90f*h,area.width,h*.07f), Application.version + "   /   " + SystemInfo.graphicsDeviceType, detail);
    }

    void OnDestroy()
    {
        Destroy(navy);
        Destroy(teal);
        Destroy(gold);
    }
}
