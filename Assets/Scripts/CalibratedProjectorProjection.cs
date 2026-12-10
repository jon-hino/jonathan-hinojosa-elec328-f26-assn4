using System;
using System.IO;
using Klak.Ndi;
using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
[DisallowMultipleComponent]
[RequireComponent(typeof(Camera), typeof(NdiSender))]
[AddComponentMenu("ELEC 328/Calibrated Projector Projection")]
public sealed class CalibratedProjectorProjection : MonoBehaviour
{
    // Kept inside this component so projects can use it without copying the
    // calibration editor's ProjectorCalibrationProfile.cs helper.
    [Serializable]
    private sealed class CalibrationProfile
    {
        private const int CurrentVersion = 1;
        private static readonly Vector2 MissingPixel = new(float.NaN, float.NaN);

        public int version;
        public int width;
        public int height;
        public Vector3 position = new(float.NaN, float.NaN, float.NaN);
        public Quaternion rotation;
        public Vector2 focalPixels = MissingPixel;
        public Vector2 principalPixels = MissingPixel;
        public float skewPixels = float.NaN;

        public static string SharedPath
        {
            get
            {
                string configured = Environment.GetEnvironmentVariable("ELEC328_PROJECTOR_PROFILE");
                if (!string.IsNullOrWhiteSpace(configured))
                {
                    string path = Environment.ExpandEnvironmentVariables(configured.Trim());
                    if (!Path.IsPathFullyQualified(path))
                        throw new ArgumentException("ELEC328_PROJECTOR_PROFILE must be an absolute path to a JSON file.");
                    return path;
                }

                if (Application.platform == RuntimePlatform.WindowsEditor ||
                    Application.platform == RuntimePlatform.WindowsPlayer)
                {
                    string common = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                    return Path.Combine(common, "ELEC328", "ProjectorCalibration", "default.projector.json");
                }
                return null;
            }
        }

        public static CalibrationProfile Parse(string json)
        {
            var parsed = new CalibrationProfile();
            JsonUtility.FromJsonOverwrite(json, parsed);
            if (parsed.version != CurrentVersion)
                throw new ArgumentException("Use a version 1 projector profile, exported after solving the point matches.");
            if (parsed.width < 32 || parsed.width > 7680 || parsed.height < 32 || parsed.height > 4320 ||
                parsed.width % 16 != 0 || parsed.height % 8 != 0)
                throw new ArgumentException("Use a projector frame width divisible by 16 and a height divisible by 8, up to 7680 × 4320.");
            float rotationLengthSquared = Quaternion.Dot(parsed.rotation, parsed.rotation);
            if (!float.IsFinite(parsed.position.sqrMagnitude) || !float.IsFinite(rotationLengthSquared) ||
                Mathf.Abs(rotationLengthSquared - 1) > 0.01f)
                throw new ArgumentException("The projector profile needs a finite position and a unit quaternion.");
            if (!float.IsFinite(parsed.focalPixels.sqrMagnitude) || parsed.focalPixels.x <= 0 || parsed.focalPixels.y <= 0 ||
                !float.IsFinite(parsed.principalPixels.sqrMagnitude) || !float.IsFinite(parsed.skewPixels))
                throw new ArgumentException("The projector profile needs valid focal lengths, principal point, and skew.");
            return parsed;
        }
    }

    [Tooltip("Assign a solved projector profile to configure the camera pose, frame, and NDI capture.")]
    [SerializeField] private TextAsset profile;
    [Tooltip("When Profile is empty, load this station's shared calibration.")]
    [SerializeField] private bool useSharedProfile;
    [SerializeField, HideInInspector] private bool useLegacyIntrinsics = true;
    [SerializeField, HideInInspector] private Vector2Int referenceSize = new(3840, 2160);
    [SerializeField, HideInInspector] private Vector2 focalPixels = new(3000, 3000);
    [SerializeField, HideInInspector] private Vector2 principalPixels = new(1919.5f, 1079.5f);
    [SerializeField, HideInInspector] private float skewPixels;

    private Camera projector;
    private NdiSender sender;
    private CalibrationProfile activeProfile;
    private volatile bool profileDirty;
    private string attemptedSource;
    private string attemptedJson;
    private RenderTexture frame;
    private RenderTexture previousTarget;
    private Rect previousRect;
    private bool previousOrthographic;
    private Vector3 previousLocalPosition;
    private Quaternion previousLocalRotation;
    private Camera previousSourceCamera;
    private CaptureMethod previousCaptureMethod;
    private bool ownsProjection;

    public RenderTexture ProjectorFrame => frame;

    private void OnEnable()
    {
        projector = GetComponent<Camera>();
        sender = GetComponent<NdiSender>();
        UpdateProfile(force: true);
        RenderPipelineManager.beginCameraRendering += ApplyBeforeRendering;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.projectChanged += MarkProfileDirty;
#endif
    }

    private void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= ApplyBeforeRendering;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.projectChanged -= MarkProfileDirty;
#endif
        ReleaseFrame();
        attemptedSource = null;
        attemptedJson = null;
        ResetProjection();
    }

    private void Update()
    {
        if (profileDirty)
            UpdateProfile();
    }

    private void OnValidate() => MarkProfileDirty();

    private void Reset()
    {
        useSharedProfile = true;
        useLegacyIntrinsics = false;
        MarkProfileDirty();
    }

    private void MarkProfileDirty() => profileDirty = true;

    [ContextMenu("Reload Projector Profile")]
    public void ReloadProfile()
    {
        if (isActiveAndEnabled && projector)
            UpdateProfile(force: true);
    }

    private void UpdateProfile(bool force = false)
    {
        profileDirty = false;
        string source = profile ? profile.name : null;
        RenderTexture nextFrame = null;
        CalibrationProfile next;
        try
        {
            string json = profile ? profile.text : null;
            if (!profile && useSharedProfile)
            {
                source = CalibrationProfile.SharedPath;
                if (source != null)
                {
                    try { json = File.ReadAllText(source); }
                    catch (FileNotFoundException) { }
                    catch (DirectoryNotFoundException) { }
                }
            }

            if (!force && source == attemptedSource && json == attemptedJson)
                return;
            attemptedSource = source;
            attemptedJson = json;
            if (json == null)
            {
                ReleaseFrame();
                if (useLegacyIntrinsics)
                    ApplyProjection();
                else
                    ResetProjection();
                return;
            }

            next = CalibrationProfile.Parse(json);
            if (Mathf.Max(next.width, next.height) > SystemInfo.maxTextureSize)
                throw new ArgumentException("The projector frame exceeds this GPU's texture size limit.");
            nextFrame = new RenderTexture(next.width, next.height, 24, RenderTextureFormat.ARGB32)
            {
                name = "Calibrated Projector Frame",
                hideFlags = HideFlags.HideAndDontSave
            };
            if (!nextFrame.Create())
                throw new InvalidOperationException("Unity could not allocate the projector frame.");
        }
        catch (Exception exception) when (exception is ArgumentException || exception is InvalidOperationException ||
                                           exception is IOException || exception is UnauthorizedAccessException)
        {
            DestroyFrame(nextFrame);
            Debug.LogError($"Projector calibration '{source ?? "shared profile"}': {exception.Message}", this);
            if (!frame)
                ApplyProjection();
            return;
        }

        ReleaseFrame();
        previousLocalPosition = transform.localPosition;
        previousLocalRotation = transform.localRotation;
        previousOrthographic = projector.orthographic;
        previousTarget = projector.targetTexture;
        previousRect = projector.rect;
        previousSourceCamera = sender.sourceCamera;
        previousCaptureMethod = sender.captureMethod;

        activeProfile = next;
        frame = nextFrame;
        transform.SetPositionAndRotation(next.position, next.rotation.normalized);
        projector.orthographic = false;
        projector.rect = new Rect(0, 0, 1, 1);
        projector.targetTexture = frame;
        sender.sourceCamera = projector;
        sender.captureMethod = CaptureMethod.Camera;
        ApplyProjection();
    }

    private void ReleaseFrame()
    {
        if (!frame)
            return;

        if (sender && sender.captureMethod == CaptureMethod.Camera && sender.sourceCamera == projector)
        {
            sender.sourceCamera = previousSourceCamera;
            sender.captureMethod = previousCaptureMethod;
        }
        if (projector)
        {
            transform.SetLocalPositionAndRotation(previousLocalPosition, previousLocalRotation);
            projector.orthographic = previousOrthographic;
            if (projector.targetTexture == frame)
                projector.targetTexture = previousTarget;
            projector.rect = previousRect;
        }
        DestroyFrame(frame);
        frame = null;
        activeProfile = null;
    }

    private static void DestroyFrame(RenderTexture texture)
    {
        if (!texture)
            return;
        texture.Release();
        if (Application.isPlaying)
            Destroy(texture);
        else
            DestroyImmediate(texture);
    }

    private void ApplyBeforeRendering(ScriptableRenderContext context, Camera renderingCamera)
    {
        if (renderingCamera == projector)
            ApplyProjection();
    }

    private void ResetProjection()
    {
        if (ownsProjection && projector)
            projector.ResetProjectionMatrix();
        ownsProjection = false;
    }

    private void ApplyProjection()
    {
        if (activeProfile == null && !useLegacyIntrinsics)
            return;
        float width = activeProfile?.width ?? referenceSize.x;
        float height = activeProfile?.height ?? referenceSize.y;
        Vector2 focal = activeProfile?.focalPixels ?? focalPixels;
        Vector2 principal = activeProfile?.principalPixels ?? principalPixels;
        float skew = activeProfile?.skewPixels ?? skewPixels;
        if (width <= 0 || height <= 0 || focal.x <= 0 || focal.y <= 0)
            return;

        float near = projector.nearClipPlane;
        float far = projector.farClipPlane;
        // Intrinsics are measured from top-left pixel centers. Unity camera space looks down -Z.
        var matrix = new Matrix4x4();
        matrix.m00 = 2 * focal.x / width;
        matrix.m01 = -2 * skew / width;
        matrix.m02 = 1 - 2 * (principal.x + 0.5f) / width;
        matrix.m11 = 2 * focal.y / height;
        matrix.m12 = 2 * (principal.y + 0.5f) / height - 1;
        matrix.m22 = -(far + near) / (far - near);
        matrix.m23 = -2 * far * near / (far - near);
        matrix.m32 = -1;
        projector.projectionMatrix = matrix;
        ownsProjection = true;
    }
}
