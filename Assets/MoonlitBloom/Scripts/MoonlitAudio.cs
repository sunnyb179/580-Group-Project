using UnityEngine;
using UnityEngine.Audio;

/// <summary>Two pooled ambience voices: quiet night insects and the closest point of the creek.</summary>
[DisallowMultipleComponent]
public sealed class MoonlitAudio : MonoBehaviour
{
    public MoonlitValley valley;
    public Transform listener;
    public AudioClip creekClip;
    public AudioClip cricketsClip;
    public AudioClip frogClip;
    public AudioMixerGroup ambienceGroup;
    [Range(-60f, 0f)] public float creekDb = -17f;
    [Range(-60f, 0f)] public float insectsDb = -25f;
    [Range(-60f, 0f)] public float frogsDb = -31f;
    [Range(0f, 1f)] public float masterVolume = .8f;
    public bool muted;
    private GameObject host;
    private AudioSource creek, insects, frogs;
    private float fade;
    private float nextFrog;
    private readonly System.Random frogRandom=new System.Random(580811);

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        host = new GameObject("Moonlit ambience voices");
        host.transform.SetParent(transform, false);
        creek = CreateVoice("Creek nearby", creekClip, 1f);
        insects = CreateVoice("Night insects", cricketsClip, 0f);
        frogs = CreateVoice("Quiet frog on the bank", frogClip, 1f, false);
        frogs.spread=20f;frogs.minDistance=5f;frogs.maxDistance=32f;
        nextFrog=Time.unscaledTime+7f;
        if (listener == null && Camera.main != null) listener = Camera.main.transform;
        fade = 0;
    }

    private AudioSource CreateVoice(string label, AudioClip clip, float spatial, bool looping=true)
    {
        var go = new GameObject(label);
        go.transform.SetParent(host.transform, false);
        var voice = go.AddComponent<AudioSource>();
        voice.clip = clip;
        voice.outputAudioMixerGroup = ambienceGroup;
        voice.loop = looping;
        voice.playOnAwake = false;
        voice.spatialBlend = spatial;
        voice.dopplerLevel = 0;
        voice.spread = spatial > 0 ? 90f : 0f;
        voice.minDistance = 4f;
        voice.maxDistance = 38f;
        voice.rolloffMode = AudioRolloffMode.Linear;
        voice.priority = 150;
        voice.volume = 0;
        if (clip != null && looping) voice.Play();
        return voice;
    }

    private void Update()
    {
        if (host == null) return;
        fade = Mathf.MoveTowards(fade, muted ? 0f : masterVolume, Time.unscaledDeltaTime * .35f);
        if (creek != null)
        {
            creek.volume = Mathf.Pow(10f, creekDb * .05f) * fade;
            if (valley != null && listener != null)
            {
                Vector3 local = valley.transform.InverseTransformPoint(listener.position);
                // The creek's analytic curve continues into streamed terrain outside the authored valley.
                float z = local.z;
                // A continuous source avoids gaps and dozens of simultaneously playing river sounds.
                Vector3 target = valley.transform.TransformPoint(new Vector3(valley.CreekX(z), valley.WaterHeight(z) + .2f, z));
                creek.transform.position = Vector3.Lerp(creek.transform.position, target, 1f - Mathf.Exp(-Time.unscaledDeltaTime * 6f));
            }
        }
        if (insects != null) insects.volume = Mathf.Pow(10f, insectsDb * .05f) * fade;
        if(frogs != null)
        {
            frogs.volume=Mathf.Pow(10f,frogsDb*.05f)*fade;
            if(Time.unscaledTime>=nextFrog && !frogs.isPlaying)
            {
                nextFrog=Time.unscaledTime+15f+(float)frogRandom.NextDouble()*16f;
                if(frogClip && valley && listener && fade>.02f)
                {
                    Vector3 local=valley.transform.InverseTransformPoint(listener.position);
                    if(Mathf.Abs(local.x-valley.CreekX(local.z))<valley.HalfWidth(local.z)+24f)
                    {
                        float z=local.z+5f+(float)frogRandom.NextDouble()*9f;
                        float side=frogRandom.Next(2)==0?-1f:1f;
                        float x=valley.CreekX(z)+side*(valley.HalfWidth(z)+.75f);
                        frogs.transform.position=valley.transform.TransformPoint(new Vector3(x,valley.Height(x,z)+.12f,z));
                        frogs.pitch=.97f+(float)frogRandom.NextDouble()*.06f;
                        frogs.Play();
                    }
                }
            }
        }
    }

    private void OnDisable()
    {
        if (host != null) Destroy(host);
        host = null;
        creek = null;
        insects = null;
        frogs = null;
        fade = 0;
    }
}
