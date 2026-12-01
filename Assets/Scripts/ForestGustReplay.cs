using System.Collections;
using UnityEngine;

public sealed class ForestGustReplay : MonoBehaviour
{
    public ForestWindField field;
    public ForestWindProbe treeA, treeB;
    public ForestWalk player;
    public Camera view;
    public Transform start, control1, control2, finish;
    public Transform gustInlet;
    [Min(0)] public float windSpeed = 3;
    [Min(.1f)] public float gustWidth = 6;
    [Min(0)] public float gustAcceleration = 12;
    [Min(.1f)] public float gustDuration = 1;
    [Min(.1f)] public float duration = 8f;
    [Range(50,100)] public float fieldOfView = 60;
    public bool Running { get; private set; }

    [ContextMenu("Play fixed camera (Play Mode)")]
    public void PlayFixed() { if (Application.isPlaying && !Running) StartCoroutine(Play(false)); }
    [ContextMenu("Play moving camera (Play Mode)")]
    public void PlayMoving() { if (Application.isPlaying && !Running) StartCoroutine(Play(true)); }

    public Vector3 Position(float t)
    {
        float u = 1-t;
        return u*u*u*start.position + 3*u*u*t*control1.position + 3*u*t*t*control2.position + t*t*t*finish.position;
    }
    public IEnumerator Play(bool moving)
    {
        if (Running) yield break;
        Running = true;
        var controller = player.GetComponent<CharacterController>();
        var effect = player.GetComponent<SpeedDatamosh>();
        bool walking = player.enabled, filtering = effect.enabled;
        Vector3 oldPosition = player.transform.position;
        Quaternion oldRotation = player.transform.rotation, oldView = view.transform.localRotation;
        float oldFov = view.fieldOfView;
        float oldSpeed = field.BackgroundWind.x, oldWidth = field.GustWidth;
        float oldAcceleration = field.GustAcceleration, oldDuration = field.GustDuration;
        Vector2 oldInlet = field.Origin+field.GustPosition01*field.Size;
        bool oldNoise = field.noiseComparison;
        player.enabled = false;
        try
        {
            controller.enabled = false;
            player.transform.position = start.position - view.transform.localPosition;
            player.transform.rotation = Quaternion.identity;
            view.transform.rotation = start.rotation;
            controller.enabled = true;
            view.fieldOfView = fieldOfView;
            effect.enabled = false;
            field.noiseComparison = false;
            field.ConfigureWind(windSpeed, new Vector2(gustInlet.position.x,gustInlet.position.z),gustWidth,gustAcceleration,gustDuration);
            field.ReplayGust();
            float begin = field.SimulationTime;
            yield return null;
            effect.enabled = filtering;
            while (field.SimulationTime - begin < duration)
            {
                float t = Mathf.Clamp01((field.SimulationTime-begin)/duration);
                float eased = t*t*(3-2*t);
                Vector3 desired = (moving ? Position(eased) : start.position) - view.transform.localPosition;
                controller.Move(desired-player.transform.position);
                if (moving)
                {
                    Vector3 ahead = Position(Mathf.Min(1,eased+.02f));
                    Vector3 direction = ahead-view.transform.position;
                    if (direction.sqrMagnitude > .001f)
                    {
                        Vector3 focus = Vector3.Lerp((treeA.transform.position+treeB.transform.position)*.5f,
                            treeB.transform.position,Mathf.SmoothStep(0,1,(t-.25f)/.25f));
                        Quaternion tracking = Quaternion.Slerp(start.rotation,Quaternion.LookRotation(focus-view.transform.position),Mathf.SmoothStep(0,1,t/.2f));
                        view.transform.rotation = Quaternion.Slerp(tracking,Quaternion.LookRotation(direction),Mathf.SmoothStep(0,1,(t-.5f)/.3f));
                    }
                }
                yield return null;
            }
        }
        finally
        {
            effect.enabled = false;
            controller.enabled = false;
            player.transform.SetPositionAndRotation(oldPosition,oldRotation);
            view.transform.localRotation = oldView;
            view.fieldOfView = oldFov;
            controller.enabled = true;
            effect.enabled = filtering;
            player.enabled = walking;
            field.noiseComparison = oldNoise;
            field.ConfigureWind(oldSpeed,oldInlet,oldWidth,oldAcceleration,oldDuration);
            field.ReplayGust();
            Running = false;
        }
    }
    private void OnDrawGizmosSelected()
    {
        if (!start || !control1 || !control2 || !finish) return;
        Gizmos.color = Color.cyan;
        for (int i=1;i<=64;i++) Gizmos.DrawLine(Position((i-1)/64f),Position(i/64f));
        Gizmos.DrawLine(start.position, control1.position);
        Gizmos.DrawLine(control2.position, finish.position);
    }
}
