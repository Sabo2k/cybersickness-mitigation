using UnityEngine;
using UnityEngine.Rendering;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Dynamisch eingeblendete, halbtransparente Kabine zur Reduktion von Cybersickness.
///
/// Verwendung: Dieses Skript auf das Objekt "XR Origin (VR)" ziehen.
/// Die Kabine wird beim Start automatisch erzeugt: getönte Glaswände (Deckkraft = Wall Opacity),
/// ein undurchsichtiger Rahmen (Kanten, Fensterrahmen, Mittelstreben) und ein dichterer Boden.
/// Sie bewegt sich mit dem XR Origin mit und blendet sich ein, sobald sich der XR Origin bewegt.
/// Beim Anhalten blendet sie sich wieder aus.
///
/// Studienbedingung umschalten: Häkchen "Cabin Enabled" im Inspector oder Taste C (Standard).
/// </summary>
[DisallowMultipleComponent]
public class ComfortCabin : MonoBehaviour
{
    public enum CabinStyle { Gondel, Holzkabine, Cockpit, Eigene }

    [Header("Studienbedingung")]
    [Tooltip("Mit Kabine (an) oder ohne Kabine (aus).")]
    public bool cabinEnabled = true;

#if ENABLE_INPUT_SYSTEM
    [Tooltip("Taste auf der PC-Tastatur, um die Kabine während der Studie an/aus zu schalten.")]
    public Key toggleKey = Key.C;

    [Tooltip("Controller-Knopf zum An-/Ausschalten der Kabine (für die Studie ausschalten).")]
    public bool useControllerToggle = true;

    [Tooltip("Eingabepfad des Knopfes. Rechts A: <XRController>{RightHand}/primaryButton, links X: <XRController>{LeftHand}/primaryButton")]
    public string controllerBinding = "<XRController>{RightHand}/primaryButton";
#endif

    [Header("Referenzen")]
    [Tooltip("Kamera des Spielers (Kopf). Leer lassen = Main Camera wird automatisch verwendet.")]
    public Transform head;

    [Header("Design")]
    [Tooltip("Farbstil der Kabine. 'Eigene' = Farben unten frei wählbar.")]
    public CabinStyle style = CabinStyle.Cockpit;

    [Tooltip("Farbe der Glasscheiben (Deckkraft wird über Wall Opacity gesteuert).")]
    public Color glassColor = new Color32(0x4F, 0xC1, 0xB5, 0xFF);

    [Tooltip("Farbe des Rahmens (Kanten, Fensterrahmen, Streben).")]
    public Color frameColor = new Color32(0x2B, 0x2F, 0x33, 0xFF);

    [Tooltip("Farbe des Bodens.")]
    public Color floorColor = new Color32(0x33, 0x38, 0x3D, 0xFF);

    [Tooltip("Breite der Rahmenstreben in Metern. 0 = kein Rahmen.")]
    public float frameWidth = 0.04f;

    [Tooltip("Mittelstrebe in der linken und rechten Wand.")]
    public bool sideMullions = true;

    [Header("Transparenz")]
    [Tooltip("Deckkraft der Glaswände. 0.5 = 50 % Durchlässigkeit (Studienbedingung).")]
    [Range(0f, 1f)] public float wallOpacity = 0.5f;

    [Tooltip("Deckkraft des Bodens (bei voll eingeblendeter Kabine).")]
    [Range(0f, 1f)] public float floorOpacity = 0.85f;

    [Header("Maße")]
    [Tooltip("Größe der Kabine in Metern: Breite (X), Höhe (Y), Tiefe (Z).")]
    public Vector3 cabinSize = new Vector3(1.6f, 2.4f, 1.6f);

    [Tooltip("Dicke der Glaswände in Metern.")]
    public float wallThickness = 0.02f;

    [Tooltip("Abstand vom Kabinenboden bis zu den Augen in Metern. Die Kabine richtet sich an der Kopfhöhe aus, " +
             "nicht an der Höhe des XR Origin. Das Fenster sitzt auf dieser Höhe.")]
    public float eyeHeightInCabin = 1.4f;

    [Header("Fenster (vorne)")]
    [Tooltip("Breite des Fensters in Metern.")]
    public float windowWidth = 0.9f;

    [Tooltip("Höhe des Fensters in Metern. Das Fenster sitzt automatisch auf Augenhöhe.")]
    public float windowHeight = 0.6f;

    [Tooltip("An: Die Kabine dreht sich mit der Blickrichtung (nur links/rechts), das Fenster ist immer vor dir. " +
             "Aus: Die Kabine bleibt in Fahrtrichtung des XR Origin ausgerichtet.")]
    public bool followHeadYaw = true;

    [Tooltip("Fenster wird bei höherer Geschwindigkeit kleiner.")]
    public bool adaptiveWindow = false;

    [Tooltip("Kleinste Fenstergröße (Faktor) bei hoher Geschwindigkeit.")]
    [Range(0.2f, 1f)] public float minWindowScale = 0.6f;

    [Tooltip("Ab dieser Geschwindigkeit (m/s) ist das Fenster am kleinsten.")]
    public float speedForMinWindow = 3f;

    [Header("Ein-/Ausblenden")]
    [Tooltip("Ab dieser Geschwindigkeit (m/s) gilt der Spieler als in Bewegung.")]
    public float moveThreshold = 0.1f;

    [Tooltip("Dauer des Einblendens in Sekunden.")]
    public float fadeInTime = 0.4f;

    [Tooltip("Dauer des Ausblendens in Sekunden.")]
    public float fadeOutTime = 0.8f;

    [Tooltip("Kabine immer zeigen (auch im Stillstand), solange sie aktiviert ist. Praktisch zum Testen.")]
    public bool alwaysVisibleWhenEnabled = false;

    [Header("Testfahrt (nur zum Ausprobieren, für die Studie ausschalten)")]
    [Tooltip("Pfeiltaste hoch gedrückt halten = in Blickrichtung fahren, Pfeil links/rechts = drehen. " +
             "Ersetzt die Kamerafahrt, solange diese noch nicht fertig ist.")]
    public bool enableTestDrive = true;

    [Tooltip("Geschwindigkeit der Testfahrt in m/s.")]
    public float testDriveSpeed = 2f;

    [Tooltip("Drehgeschwindigkeit der Testfahrt in Grad pro Sekunde.")]
    public float testTurnSpeed = 45f;

    /// <summary>Aktuelle (geglättete) Geschwindigkeit des XR Origin in m/s.</summary>
    public float CurrentSpeed => speed;

    /// <summary>Aktuelle Deckkraft des Glases (0 = unsichtbar).</summary>
    public float CurrentAlpha => alpha;

    Transform root;

    #if ENABLE_INPUT_SYSTEM
        InputAction controllerToggle;
    #endif

    Material glassMaterial, frameMaterial, floorMaterial;
    Renderer[] renderers;

    Transform frontLeft, frontRight, frontTop, frontBottom;           // Glas um das Fenster
    Transform winFrameLeft, winFrameRight, winFrameTop, winFrameBottom; // Fensterrahmen

    Vector3 lastPosition;
    float speed;
    float alpha;
    float windowScale = 1f;
    float eyeHeight = 1.4f;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");

    // ---------------------------------------------------------------------
    // Unity-Ereignisse
    // ---------------------------------------------------------------------

    void OnValidate()
    {
        ApplyStylePreset();
    }

#if ENABLE_INPUT_SYSTEM
    void OnEnable()
    {
        if (!useControllerToggle) return;
        controllerToggle = new InputAction("CabinToggle", InputActionType.Button, controllerBinding);
        controllerToggle.performed += OnControllerToggle;
        controllerToggle.Enable();
    }

    void OnDisable()
    {
        if (controllerToggle == null) return;
        controllerToggle.performed -= OnControllerToggle;
        controllerToggle.Disable();
        controllerToggle.Dispose();
        controllerToggle = null;
    }

    void OnControllerToggle(InputAction.CallbackContext ctx)
    {
        cabinEnabled = !cabinEnabled;
        Debug.Log("[ComfortCabin] Kabine " + (cabinEnabled ? "AN" : "AUS"));
    }
#endif

    void Start()
    {
        if (head == null && Camera.main != null)
            head = Camera.main.transform;

        ApplyStylePreset();
        glassMaterial = CreateTransparentMaterial("ComfortCabin Glas", (int)RenderQueue.Transparent);
        floorMaterial = CreateTransparentMaterial("ComfortCabin Boden", (int)RenderQueue.Transparent - 1);
        frameMaterial = CreateTransparentMaterial("ComfortCabin Rahmen", (int)RenderQueue.Transparent + 1);
        BuildCabin();

        lastPosition = transform.position;
        alpha = 0f;
        ApplyAlpha(alpha);
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb[toggleKey].wasPressedThisFrame)
        {
            cabinEnabled = !cabinEnabled;
            Debug.Log("[ComfortCabin] Kabine " + (cabinEnabled ? "AN" : "AUS"));
        }

        if (enableTestDrive)
        {
            if (kb.upArrowKey.isPressed)
                transform.position += HeadForwardFlat() * testDriveSpeed * Time.deltaTime;
            if (kb.downArrowKey.isPressed)
                transform.position -= HeadForwardFlat() * testDriveSpeed * Time.deltaTime;
            if (kb.leftArrowKey.isPressed)
                transform.Rotate(0f, -testTurnSpeed * Time.deltaTime, 0f, Space.World);
            if (kb.rightArrowKey.isPressed)
                transform.Rotate(0f, testTurnSpeed * Time.deltaTime, 0f, Space.World);
        }
#endif
    }

    // LateUpdate, damit die Bewegung des XR Origin (z. B. durch die Kamerafahrt) in diesem Frame schon passiert ist.
    void LateUpdate()
    {
        if (root == null) return;

        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        // 1. Geschwindigkeit des XR Origin messen (geglättet)
        Vector3 position = transform.position;
        float rawSpeed = (position - lastPosition).magnitude / dt;
        lastPosition = position;
        speed = Mathf.Lerp(speed, rawSpeed, 1f - Mathf.Exp(-10f * dt));

        // 2. Ziel-Deckkraft bestimmen und weich dorthin blenden
        bool moving = speed > moveThreshold;
        float targetAlpha = (cabinEnabled && (moving || alwaysVisibleWhenEnabled)) ? wallOpacity : 0f;
        float fadeTime = targetAlpha > alpha ? fadeInTime : fadeOutTime;
        float rate = Mathf.Max(wallOpacity, 0.01f) / Mathf.Max(0.01f, fadeTime);
        alpha = Mathf.MoveTowards(alpha, targetAlpha, rate * dt);

        // 3. Fenstergröße (optional geschwindigkeitsabhängig)
        float targetScale = adaptiveWindow
            ? Mathf.Lerp(1f, minWindowScale, Mathf.Clamp01(speed / Mathf.Max(0.01f, speedForMinWindow)))
            : 1f;
        windowScale = Mathf.MoveTowards(windowScale, targetScale, dt);

        // 4. Kabine um den Kopf zentrieren und Fenster anordnen
        FollowHead();
        LayoutFrontWall();
        ApplyAlpha(alpha);
    }

    void OnDestroy()
    {
        if (root != null) Destroy(root.gameObject);
        if (glassMaterial != null) Destroy(glassMaterial);
        if (frameMaterial != null) Destroy(frameMaterial);
        if (floorMaterial != null) Destroy(floorMaterial);
    }

    // ---------------------------------------------------------------------
    // Design-Vorlagen
    // ---------------------------------------------------------------------

    void ApplyStylePreset()
    {
        switch (style)
        {
            case CabinStyle.Gondel:
                glassColor = new Color32(0x6F, 0xA8, 0xD6, 0xFF);
                frameColor = new Color32(0x3A, 0x45, 0x52, 0xFF);
                floorColor = new Color32(0x4A, 0x55, 0x63, 0xFF);
                break;
            case CabinStyle.Holzkabine:
                glassColor = new Color32(0xE8, 0xB4, 0x6A, 0xFF);
                frameColor = new Color32(0x6B, 0x44, 0x23, 0xFF);
                floorColor = new Color32(0x7A, 0x52, 0x30, 0xFF);
                break;
            case CabinStyle.Cockpit:
                glassColor = new Color32(0x4F, 0xC1, 0xB5, 0xFF);
                frameColor = new Color32(0x2B, 0x2F, 0x33, 0xFF);
                floorColor = new Color32(0x33, 0x38, 0x3D, 0xFF);
                break;
            case CabinStyle.Eigene:
                break; // Farben bleiben, wie im Inspector eingestellt
        }
    }

    // ---------------------------------------------------------------------
    // Aufbau
    // ---------------------------------------------------------------------

    void BuildCabin()
    {
        root = new GameObject("ComfortCabin (generiert)").transform;
        root.SetParent(transform, false);
        root.localPosition = Vector3.zero;
        root.localRotation = Quaternion.identity;

        float w = cabinSize.x, h = cabinSize.y, d = cabinSize.z, t = wallThickness;

        // Boden (dichter)
        CreatePanel("Boden", floorMaterial, new Vector3(0f, 0.01f, 0f), new Vector3(w, t, d));

        // Glas
        CreatePanel("Glas Decke",  glassMaterial, new Vector3(0f, h, 0f),           new Vector3(w, t, d));
        CreatePanel("Glas Hinten", glassMaterial, new Vector3(0f, h / 2f, -d / 2f), new Vector3(w, h, t));
        CreatePanel("Glas Links",  glassMaterial, new Vector3(-w / 2f, h / 2f, 0f), new Vector3(t, h, d));
        CreatePanel("Glas Rechts", glassMaterial, new Vector3(w / 2f, h / 2f, 0f),  new Vector3(t, h, d));

        frontLeft   = CreatePanel("Glas Vorne Links",  glassMaterial, Vector3.zero, Vector3.one);
        frontRight  = CreatePanel("Glas Vorne Rechts", glassMaterial, Vector3.zero, Vector3.one);
        frontTop    = CreatePanel("Glas Vorne Oben",   glassMaterial, Vector3.zero, Vector3.one);
        frontBottom = CreatePanel("Glas Vorne Unten",  glassMaterial, Vector3.zero, Vector3.one);

        // Rahmen
        if (frameWidth > 0f)
        {
            float f = frameWidth;
            float hw = w / 2f, hd = d / 2f;

            // 4 senkrechte Eckstreben
            CreatePanel("Rahmen Ecke VL", frameMaterial, new Vector3(-hw, h / 2f,  hd), new Vector3(f, h, f));
            CreatePanel("Rahmen Ecke VR", frameMaterial, new Vector3( hw, h / 2f,  hd), new Vector3(f, h, f));
            CreatePanel("Rahmen Ecke HL", frameMaterial, new Vector3(-hw, h / 2f, -hd), new Vector3(f, h, f));
            CreatePanel("Rahmen Ecke HR", frameMaterial, new Vector3( hw, h / 2f, -hd), new Vector3(f, h, f));

            // Kanten oben und unten (je 4)
            foreach (float y in new[] { 0.02f, h })
            {
                CreatePanel("Rahmen Kante Vorne",  frameMaterial, new Vector3(0f, y,  hd), new Vector3(w + f, f, f));
                CreatePanel("Rahmen Kante Hinten", frameMaterial, new Vector3(0f, y, -hd), new Vector3(w + f, f, f));
                CreatePanel("Rahmen Kante Links",  frameMaterial, new Vector3(-hw, y, 0f), new Vector3(f, f, d + f));
                CreatePanel("Rahmen Kante Rechts", frameMaterial, new Vector3( hw, y, 0f), new Vector3(f, f, d + f));
            }

            // Mittelstreben in den Seitenwänden
            if (sideMullions)
            {
                CreatePanel("Rahmen Strebe Links",  frameMaterial, new Vector3(-hw, h / 2f, 0f), new Vector3(f, h, f));
                CreatePanel("Rahmen Strebe Rechts", frameMaterial, new Vector3( hw, h / 2f, 0f), new Vector3(f, h, f));
            }

            // Fensterrahmen (wird in LayoutFrontWall positioniert)
            winFrameLeft   = CreatePanel("Fensterrahmen Links",  frameMaterial, Vector3.zero, Vector3.one);
            winFrameRight  = CreatePanel("Fensterrahmen Rechts", frameMaterial, Vector3.zero, Vector3.one);
            winFrameTop    = CreatePanel("Fensterrahmen Oben",   frameMaterial, Vector3.zero, Vector3.one);
            winFrameBottom = CreatePanel("Fensterrahmen Unten",  frameMaterial, Vector3.zero, Vector3.one);
        }

        renderers = root.GetComponentsInChildren<Renderer>();
        LayoutFrontWall();
    }

    Transform CreatePanel(string panelName, Material mat, Vector3 localPosition, Vector3 localScale)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = panelName;

        Collider col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);

        Renderer r = go.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;

        Transform tr = go.transform;
        tr.SetParent(root, false);
        tr.localPosition = localPosition;
        tr.localRotation = Quaternion.identity;
        tr.localScale = localScale;
        return tr;
    }

    // Vordere Wand: 4 Glasstreifen um das Fenster herum + Fensterrahmen.
    void LayoutFrontWall()
    {
        if (frontLeft == null) return;

        float w = cabinSize.x, h = cabinSize.y, d = cabinSize.z, t = wallThickness;
        float ww = Mathf.Clamp(windowWidth * windowScale, 0.05f, w - 0.02f);
        float wh = Mathf.Clamp(windowHeight * windowScale, 0.05f, h - 0.02f);
        float cy = Mathf.Clamp(eyeHeight, wh / 2f + 0.01f, h - wh / 2f - 0.01f);
        float z = d / 2f;

        float side = (w - ww) / 2f;
        SetPanel(frontLeft,  new Vector3(-(ww / 2f + side / 2f), h / 2f, z), new Vector3(side, h, t));
        SetPanel(frontRight, new Vector3(ww / 2f + side / 2f, h / 2f, z),    new Vector3(side, h, t));

        float bottom = cy - wh / 2f;
        float top = h - (cy + wh / 2f);
        SetPanel(frontBottom, new Vector3(0f, bottom / 2f, z),             new Vector3(ww, bottom, t));
        SetPanel(frontTop,    new Vector3(0f, cy + wh / 2f + top / 2f, z), new Vector3(ww, top, t));

        if (winFrameLeft != null)
        {
            float f = frameWidth;
            SetPanel(winFrameLeft,   new Vector3(-ww / 2f, cy, z),  new Vector3(f, wh + f, f));
            SetPanel(winFrameRight,  new Vector3( ww / 2f, cy, z),  new Vector3(f, wh + f, f));
            SetPanel(winFrameTop,    new Vector3(0f, cy + wh / 2f, z), new Vector3(ww + f, f, f));
            SetPanel(winFrameBottom, new Vector3(0f, cy - wh / 2f, z), new Vector3(ww + f, f, f));
        }
    }

    static void SetPanel(Transform panel, Vector3 localPosition, Vector3 localScale)
    {
        panel.localPosition = localPosition;
        panel.localScale = localScale;
    }

    // Kabine folgt der Kopfposition, damit man nicht aus ihr herausläuft.
    // Höhe: Kabinenboden liegt "eyeHeightInCabin" unter den Augen (unabhängig davon, wo der XR Origin liegt).
    void FollowHead()
    {
        eyeHeight = Mathf.Clamp(eyeHeightInCabin, 0.3f, cabinSize.y - 0.2f);
        if (head == null) return;

        Vector3 local = transform.InverseTransformPoint(head.position);
        root.localPosition = new Vector3(local.x, local.y - eyeHeight, local.z);
        root.localRotation = followHeadYaw ? HeadYawLocal() : Quaternion.identity;
    }

    // Drehung des Kopfes um die Hochachse, relativ zum XR Origin (Neigen/Kippen wird ignoriert).
    Quaternion HeadYawLocal()
    {
        Vector3 f = transform.InverseTransformDirection(head.forward);
        f.y = 0f;
        if (f.sqrMagnitude < 1e-4f) return root != null ? root.localRotation : Quaternion.identity;
        return Quaternion.LookRotation(f.normalized, Vector3.up);
    }

    // Horizontale Blickrichtung in Weltkoordinaten (für die Testfahrt).
    Vector3 HeadForwardFlat()
    {
        Vector3 f = head != null ? head.forward : transform.forward;
        f.y = 0f;
        return f.sqrMagnitude < 1e-4f ? transform.forward : f.normalized;
    }

    // ---------------------------------------------------------------------
    // Material / Transparenz
    // ---------------------------------------------------------------------

    Material CreateTransparentMaterial(string materialName, int renderQueue)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
        if (shader == null)
        {
            Debug.LogWarning("[ComfortCabin] URP-Unlit-Shader nicht gefunden, verwende Sprites/Default.");
            shader = Shader.Find("Sprites/Default");
        }

        Material m = new Material(shader) { name = materialName + " (generiert)" };

        // URP Unlit auf "Transparent" umstellen
        m.SetFloat("_Surface", 1f);   // 0 = Opaque, 1 = Transparent
        m.SetFloat("_Blend", 0f);     // Alpha-Blending
        m.SetFloat("_AlphaClip", 0f);
        m.SetFloat("_Cull", 0f);      // beidseitig sichtbar
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.SetOverrideTag("RenderType", "Transparent");
        m.renderQueue = renderQueue;

        return m;
    }

    // a = aktuelle Glas-Deckkraft (0 .. wallOpacity). Rahmen und Boden blenden im gleichen Verhältnis mit.
    void ApplyAlpha(float a)
    {
        float fade = wallOpacity > 0.001f ? Mathf.Clamp01(a / wallOpacity) : 0f;

        SetColor(glassMaterial, glassColor, a);
        SetColor(frameMaterial, frameColor, fade);
        SetColor(floorMaterial, floorColor, fade * floorOpacity);

        bool visible = fade > 0.001f;
        if (renderers != null)
            foreach (Renderer r in renderers)
                if (r != null && r.enabled != visible) r.enabled = visible;
    }

    static void SetColor(Material m, Color c, float a)
    {
        if (m == null) return;
        c.a = a;
        if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, c);
        if (m.HasProperty(ColorId)) m.SetColor(ColorId, c);
    }
}
