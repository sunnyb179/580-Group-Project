using UnityEngine;

public enum DatamoshDemo
{
    Manual,
    Strafe,
    Rotate,
    MoveAndRotate,
    MovingObject,
    Fov,
    TrackObject
}

[DisallowMultipleComponent]
public sealed class DatamoshTestMotion : MonoBehaviour
{
    private const float DefaultWarmupSeconds = 0.5f;
    private const float DefaultMotionSeconds = 6f;
    private const float DefaultHoldSeconds = 2f;
    private const float DefaultStrafeDistance = 3f;
    private const float DefaultTurnDegrees = 25f;
    private const float DefaultFovAmplitude = 12f;

    public RelativeDatamosh effect;
    public Camera viewCamera;
    public Transform player;
    public ForestWalk manualController;
    public CharacterController collisionController;
    public Transform movingObject;
    public ForestWindField windField;
    [Min(0f)] public float warmupSeconds = DefaultWarmupSeconds;
    [Min(1f)] public float motionSeconds = DefaultMotionSeconds;
    [Min(0f)] public float holdSeconds = DefaultHoldSeconds;
    [Min(0f)] public float strafeDistance = DefaultStrafeDistance;
    [Range(0f, 60f)] public float turnDegrees = DefaultTurnDegrees;
    [Range(0f, 25f)] public float fovAmplitude = DefaultFovAmplitude;
    [SerializeField] private DatamoshDemo demo;

    private bool captured;
    private bool ownsManualControls;
    private bool manualWasEnabled;
    private bool collisionWasEnabled;
    private bool objectWasActive;
    private Vector3 playerPosition;
    private Quaternion playerRotation;
    private Vector3 cameraLocalPosition;
    private Quaternion cameraLocalRotation;
    private float cameraFov;
    private Vector3 objectPosition;
    private Quaternion objectRotation;

    public DatamoshDemo CurrentDemo => demo;
    public float Elapsed { get; private set; }
    public bool IsHolding => demo != DatamoshDemo.Manual && Elapsed >= warmupSeconds + motionSeconds;
    public string Status => demo == DatamoshDemo.Manual
        ? "Manual exploration. Replay returns to the saved viewpoint."
        : Elapsed < warmupSeconds ? "Warming up at the starting viewpoint."
        : IsHolding ? "Holding still. Replay to repeat the same path."
        : $"Demo: {Elapsed - warmupSeconds:0.0} / {motionSeconds:0.0} s";

    private void OnEnable()
    {
        if (captured && demo != DatamoshDemo.Manual) Replay();
    }

    private void Start()
    {
        if (!captured) Replay();
    }

    private bool CaptureBaseline()
    {
        if (captured) return true;
        if (viewCamera == null && effect != null) viewCamera = effect.GetComponent<Camera>();
        if (viewCamera == null) return false;
        if (player == null) player = viewCamera.transform.parent != null ? viewCamera.transform.parent : viewCamera.transform;
        if (manualController == null) manualController = player.GetComponent<ForestWalk>();
        if (collisionController == null) collisionController = player.GetComponent<CharacterController>();
        playerPosition = player.position;
        playerRotation = player.rotation;
        cameraLocalPosition = viewCamera.transform.localPosition;
        cameraLocalRotation = viewCamera.transform.localRotation;
        cameraFov = viewCamera.fieldOfView;
        if (movingObject != null)
        {
            objectPosition = movingObject.position;
            objectRotation = movingObject.rotation;
            objectWasActive = movingObject.gameObject.activeSelf;
        }
        captured = true;
        return true;
    }

    public void SetDemo(DatamoshDemo value)
    {
        demo = value;
        Replay();
    }

    public void Replay()
    {
        if (!CaptureBaseline()) return;
        SuspendManualControls();
        RestoreViewpoint();
        Elapsed = 0f;
        if (movingObject != null)
            movingObject.gameObject.SetActive(demo == DatamoshDemo.MovingObject || demo == DatamoshDemo.TrackObject);
        if (demo == DatamoshDemo.Manual)
        {
            if (movingObject != null) movingObject.gameObject.SetActive(objectWasActive);
            RestoreManualControls();
        }
        if (windField != null) windField.ReplayGust();
        if (effect != null) effect.RequestReset();
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResetViewpoint()
    {
        SetDemo(DatamoshDemo.Manual);
    }

    public void RestoreDefaults()
    {
        warmupSeconds = DefaultWarmupSeconds;
        motionSeconds = DefaultMotionSeconds;
        holdSeconds = DefaultHoldSeconds;
        strafeDistance = DefaultStrafeDistance;
        turnDegrees = DefaultTurnDegrees;
        fovAmplitude = DefaultFovAmplitude;
        SetDemo(DatamoshDemo.Manual);
    }

    private void Update()
    {
        if (!captured || demo == DatamoshDemo.Manual || player == null || viewCamera == null) return;
        float duration = Mathf.Max(1f, motionSeconds);
        Elapsed = Mathf.Min(Elapsed + Time.deltaTime, warmupSeconds + duration + holdSeconds);
        float progress = Mathf.Clamp01((Elapsed - warmupSeconds) / duration);
        float cycle = progress <= 0f || progress >= 1f ? 0f
            : Mathf.Sin(Mathf.SmoothStep(0f, 1f, progress) * Mathf.PI * 2f);
        Vector3 translation = playerRotation * Vector3.right * (strafeDistance * cycle);
        bool translateCamera = demo == DatamoshDemo.Strafe || demo == DatamoshDemo.MoveAndRotate || demo == DatamoshDemo.TrackObject;
        player.position = playerPosition + (translateCamera ? translation : Vector3.zero);
        float yaw = demo == DatamoshDemo.Rotate || demo == DatamoshDemo.MoveAndRotate ? turnDegrees * cycle : 0f;
        player.rotation = playerRotation * Quaternion.Euler(0f, yaw, 0f);
        viewCamera.fieldOfView = demo == DatamoshDemo.Fov ? Mathf.Clamp(cameraFov + fovAmplitude * cycle, 15f, 110f) : cameraFov;
        if (movingObject != null)
        {
            Vector3 offset = demo == DatamoshDemo.MovingObject ? translation * 1.5f
                : demo == DatamoshDemo.TrackObject ? translation : Vector3.zero;
            movingObject.SetPositionAndRotation(objectPosition + offset, objectRotation);
        }
    }

    private void SuspendManualControls()
    {
        if (!ownsManualControls)
        {
            manualWasEnabled = manualController != null && manualController.enabled;
            collisionWasEnabled = collisionController != null && collisionController.enabled;
            ownsManualControls = true;
        }
        if (manualController != null) manualController.enabled = false;
        if (collisionController != null) collisionController.enabled = false;
    }

    private void RestoreManualControls()
    {
        if (!ownsManualControls) return;
        if (collisionController != null) collisionController.enabled = collisionWasEnabled;
        if (manualController != null) manualController.enabled = manualWasEnabled;
        ownsManualControls = false;
    }

    private void RestoreViewpoint()
    {
        player.SetPositionAndRotation(playerPosition, playerRotation);
        if (viewCamera.transform != player)
        {
            viewCamera.transform.localPosition = cameraLocalPosition;
            viewCamera.transform.localRotation = cameraLocalRotation;
        }
        viewCamera.fieldOfView = cameraFov;
        if (manualController != null)
        {
            float pitch = Mathf.DeltaAngle(0f, cameraLocalRotation.eulerAngles.x);
            manualController.ResetMotion(pitch);
        }
        if (movingObject != null) movingObject.SetPositionAndRotation(objectPosition, objectRotation);
    }

    private void OnDisable()
    {
        if (!ownsManualControls) return;
        SuspendManualControls();
        if (captured && player != null && viewCamera != null) RestoreViewpoint();
        RestoreManualControls();
        if (movingObject != null) movingObject.gameObject.SetActive(objectWasActive);
        if (effect != null) effect.RequestReset();
    }
}
