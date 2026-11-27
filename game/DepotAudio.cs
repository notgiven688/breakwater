using System.Buffers.Binary;
using Godot;

namespace FaultlineDemo;

internal sealed partial class DepotAudio : Node3D
{
    private const string MixBus = "Breakwater";
    private const string InteriorBus = "Depot reflections";
    private const string MusicBus = "Breakwater music";
    private const string ThunderBus = "Harbor thunder";
    private const float MusicIntroGain = -17;
    private const int VoiceCount = 12;

    private enum Surface { Concrete, Steel, Timber, Glass }

    private readonly record struct ContactSound(Vector3 Position, Surface Material, float Strength, float Rank);

    private readonly AudioStreamPlayer report = new() { MaxPolyphony = 2 };
    private readonly AudioStreamPlayer body = new();
    private readonly AudioStreamPlayer reportTail = new() { MaxPolyphony = 2 };
    private readonly AudioStreamPlayer action = new();
    private readonly AudioStreamPlayer steps = new();
    private readonly AudioStreamPlayer focus = new();
    private readonly AudioStreamPlayer inside = new();
    private readonly AudioStreamPlayer outside = new();
    private readonly AudioStreamPlayer thunder = new() { Name = "Distant thunder", VolumeDb = -8 };
    private readonly AudioStreamPlayer music = new() { Name = "Open Warfare", VolumeDb = MusicIntroGain };
    private readonly AudioStreamPlayer3D[] voices = new AudioStreamPlayer3D[VoiceCount];
    private readonly float[] voicePriorities = new float[VoiceCount];
    private readonly float[] fractureCooldowns = new float[4];
    private readonly AudioStream[] materials = new AudioStream[4];
    private AudioStream pump = null!, insert = null!, dry = null!, boots = null!, wetBoots = null!;
    private AudioStream casing = null!, shockwave = null!, collapse = null!, focusIn = null!, focusOut = null!;
    private AudioStream grenadeWarning = null!;
    private AudioStreamWav? propaneHiss;
    private AudioEffectLowPassFilter lowPass = null!;
    private AudioEffectLowPassFilter musicLowPass = null!;
    private AudioEffectLowPassFilter thunderLowPass = null!;
    private AudioEffectReverb reverb = null!;
    private ContactSound contact;
    private Vector3 listener;
    private float contactCooldown, exposure, transientDuck;
    private float musicGain = MusicIntroGain, combatIntensity;
    private bool slowed;

    public override void _Ready()
    {
        Name = "Depot sound";
        int mix = Bus(MixBus, "Master");
        if (AudioServer.GetBusEffectCount(mix) == 0)
            AudioServer.AddBusEffect(mix, new AudioEffectHardLimiter { CeilingDb = -1.3f, Release = 0.084f });
        int room = Bus(InteriorBus, MixBus);
        if (AudioServer.GetBusEffectCount(room) == 0)
        {
            AudioServer.AddBusEffect(room, new AudioEffectLowPassFilter { CutoffHz = 17500, Resonance = 0.52f });
            AudioServer.AddBusEffect(room, new AudioEffectReverb
            {
                RoomSize = 0.62f, Damping = 0.59f, Wet = 0.19f, Dry = 1, PredelayMsec = 27, Hipass = 0.37f
            });
        }
        lowPass = (AudioEffectLowPassFilter)AudioServer.GetBusEffect(room, 0);
        reverb = (AudioEffectReverb)AudioServer.GetBusEffect(room, 1);
        int score = Bus(MusicBus, MixBus);
        if (AudioServer.GetBusEffectCount(score) == 0)
            AudioServer.AddBusEffect(score, new AudioEffectLowPassFilter { CutoffHz = 20000, Resonance = 0.5f });
        musicLowPass = (AudioEffectLowPassFilter)AudioServer.GetBusEffect(score, 0);
        music.Bus = MusicBus;
        music.Stream = GD.Load<AudioStreamOggVorbis>("res://assets/audio/open-warfare.ogg");
        AddChild(music);
        int storm = Bus(ThunderBus, MixBus);
        if (AudioServer.GetBusEffectCount(storm) == 0)
            AudioServer.AddBusEffect(storm, new AudioEffectLowPassFilter { CutoffHz = 720, Resonance = 0.5f });
        thunderLowPass = (AudioEffectLowPassFilter)AudioServer.GetBusEffect(storm, 0);
        thunder.Bus = ThunderBus;
        thunder.Stream = GD.Load<AudioStreamOggVorbis>("res://assets/audio/harbor-thunder.ogg");
        AddChild(thunder);

        foreach (AudioStreamPlayer player in new[] { report, body, reportTail, action, steps, focus, inside, outside })
        {
            player.Bus = MixBus;
            AddChild(player);
        }
        report.Stream = Variants("shot", 2, 0.3f);
        body.Stream = Clip("shot-body");
        reportTail.Stream = Clip("shot-room");
        steps.Bus = InteriorBus;
        for (int index = 0; index < VoiceCount; index++)
        {
            var player = new AudioStreamPlayer3D
            {
                Bus = InteriorBus, UnitSize = 8, MaxDistance = 58, PanningStrength = 1.16f,
                AttenuationFilterCutoffHz = 3900, AttenuationFilterDb = -15
            };
            voices[index] = player;
            AddChild(player);
        }

        pump = Clip("pump");
        insert = Variants("insert", 2, 0.85f);
        dry = Clip("dry");
        boots = Variants("boot", 4, 0.8f);
        wetBoots = Variants("wet-boot", 3, 0.8f);
        casing = Variants("casing", 3, 1.1f);
        shockwave = Clip("shockwave");
        collapse = Clip("collapse");
        focusIn = Clip("focus-in");
        focusOut = Clip("focus-out");
        grenadeWarning = Clip("grenade-warning");
        materials[(int)Surface.Concrete] = Variants("concrete", 2, 1.1f);
        materials[(int)Surface.Steel] = Variants("steel", 3, 1.3f);
        materials[(int)Surface.Timber] = Variants("wood", 2, 1.1f);
        materials[(int)Surface.Glass] = Clip("glass");
        StartRain(inside, "rain-roof", 0);
        StartRain(outside, "rain-open", 3.7f);
    }

    internal bool HasEvents => report.Playing || body.Playing || reportTail.Playing || action.Playing || focus.Playing ||
        voices.Any(voice => voice.Playing);

    internal bool CanNominateContact => contactCooldown <= 0;

    internal void StartMusic() => music.Play();

    internal static void SetMusicVolume(double percent)
    {
        int index = AudioServer.GetBusIndex(MusicBus);
        if (index < 0) return;
        AudioServer.SetBusMute(index, percent == 0);
        if (percent > 0) AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb((float)(percent / 100)));
    }

    internal void Advance(float delta, Vector3 camera, float rate, bool sentryChase = false)
    {
        listener = camera;
        float blend = 1 - Mathf.Exp(-delta * 6.3f);
        exposure = Mathf.Lerp(exposure, Openness(camera), blend);
        float amount = 1 - rate;
        float outsideLevel = Mathf.SmoothStep(0, 1, exposure);
        transientDuck = Mathf.MoveToward(transientDuck, 0, delta * 13.5f);
        inside.VolumeDb = Mathf.Lerp(-3.4f, -19, outsideLevel) - transientDuck - amount * 3.1f;
        outside.VolumeDb = Mathf.Lerp(-20, -2.2f, outsideLevel) - transientDuck - amount * 4.0f;
        inside.PitchScale = outside.PitchScale = Mathf.Lerp(0.79f, 1, rate);
        thunder.VolumeDb = Mathf.Lerp(-10.5f, -3.4f, outsideLevel) - transientDuck * 0.34f;
        thunderLowPass.CutoffHz = Mathf.Lerp(670, 5500, outsideLevel);
        lowPass.CutoffHz = Mathf.Lerp(2100, 17600, rate * rate);
        reverb.Wet = Mathf.Lerp(0.20f + amount * 0.08f, 0.052f, exposure);
        reverb.RoomSize = Mathf.Lerp(0.66f + amount * 0.10f, 0.32f, exposure);
        if (music.Playing)
        {
            combatIntensity = Mathf.MoveToward(combatIntensity, sentryChase ? 1 : 0, delta * (sentryChase ? 2.4f : 0.32f));
            musicGain = Mathf.MoveToward(musicGain, Mathf.Lerp(-4.5f, -2.5f, combatIntensity), delta * 22);
            music.VolumeDb = musicGain - transientDuck * 0.25f - amount * 0.65f;
            musicLowPass.CutoffHz = Mathf.Lerp(6200, 20000, rate * rate);
        }

        if (!slowed && rate < 0.55f)
        {
            slowed = true;
            Play(focus, focusIn, -12.6f);
        }
        else if (slowed && rate > 0.78f)
        {
            slowed = false;
            Play(focus, focusOut, -15.0f);
        }
        for (int index = 0; index < fractureCooldowns.Length; index++) fractureCooldowns[index] -= delta;
    }

    internal void Shot(float rate)
    {
        report.VolumeDb = 1.4f;
        report.PitchScale = Mathf.Lerp(0.91f, 1.0f, rate);
        report.Play();
        body.VolumeDb = -2.3f;
        body.PitchScale = Mathf.Lerp(0.85f, 1, rate);
        body.Play();
        reportTail.VolumeDb = Mathf.Lerp(-4.5f, -19, exposure);
        reportTail.PitchScale = Mathf.Lerp(0.83f, 1, rate);
        reportTail.Play();
        transientDuck = Mathf.Max(transientDuck, 7.5f);
    }

    internal void PlayThunder(float pitch)
    {
        thunder.PitchScale = pitch;
        thunder.Play();
    }

    internal void Pump() => Play(action, pump, -7.2f, 1.18f);
    internal void Insert() => Play(action, insert, -7.5f);
    internal void Empty() => Play(action, dry, -9.0f);

    internal void Casing(Vector3 at, float rate) => Emit(at, casing, -15, Mathf.Lerp(0.80f, 1, rate), 1.1f);

    internal void SurfaceImpact(Vector3 at, string material, float rate)
    {
        Surface surface = MaterialOf(material);
        AudioStream sample = surface == Surface.Steel ? casing : materials[(int)surface];
        Emit(at, sample, -13.5f, Mathf.Lerp(0.94f, 1.22f, rate), 3);
    }

    internal void Step(Vector3 at, bool landed, float rate)
    {
        AudioStream sample = Openness(at) > 0.77f ? wetBoots : boots;
        Play(steps, sample, landed ? -7.5f : -13.5f, Mathf.Lerp(0.84f, 1, rate) * (landed ? 0.83f : 1));
    }

    internal void GrenadeThrow() => Play(action, dry, -7.5f, 0.92f);

    internal void GrenadeBounce(Vector3 at, float speed, float rate) =>
        Emit(at, casing, Mathf.Lerp(-25, -10, Mathf.Clamp(speed / 9, 0, 1)), Mathf.Lerp(0.55f, 0.77f, rate), 2.6f);

    internal void GrenadeWarning(Vector3 at, float rate) =>
        Emit(at, grenadeWarning, -8.2f, Mathf.Lerp(0.72f, 1, rate), 7);

    internal void GrenadeBlast(Vector3 at, float rate)
    {
        Emit(at, shockwave, 1.1f, Mathf.Lerp(0.68f, 0.87f, rate), 15);
        Emit(at, collapse, -10.2f, Mathf.Lerp(0.81f, 1.17f, rate), 10);
        transientDuck = Mathf.Max(transientDuck, 8.2f / (1 + 0.035f * at.DistanceSquaredTo(listener)));
    }

    internal AudioStreamPlayer3D AttachPropaneHiss(Node3D nozzle)
    {
        propaneHiss ??= BuildPropaneHiss();
        var player = new AudioStreamPlayer3D
        {
            Name = "Propane hiss", Bus = InteriorBus, Stream = propaneHiss,
            UnitSize = 3.4f, MaxDistance = 16, VolumeDb = -44,
            AttenuationFilterCutoffHz = 5200, AttenuationFilterDb = -15
        };
        nozzle.AddChild(player);
        player.Play();
        return player;
    }

    private static AudioStreamWav BuildPropaneHiss()
    {
        const int sampleRate = 24000, samples = sampleRate * 2;
        var data = new byte[samples * sizeof(short)];
        var random = new Random(3181);
        float fast = 0, slow = 0;
        for (int index = 0; index < samples; index++)
        {
            float noise = random.NextSingle() * 2 - 1;
            fast += (noise - fast) * 0.46f;
            slow += (noise - slow) * 0.055f;
            float pulse = 0.83f + 0.12f * Mathf.Sin(index * Mathf.Tau * 4 / samples);
            float edge = Mathf.Min(1, Mathf.Min(index, samples - 1 - index) / 120f);
            short sample = (short)(short.MaxValue * ((fast - slow) * 0.76f + noise * 0.17f) * pulse * edge);
            BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(index * sizeof(short)), sample);
        }
        return new AudioStreamWav
        {
            Format = AudioStreamWav.FormatEnum.Format16Bits, MixRate = sampleRate, Data = data,
            LoopMode = AudioStreamWav.LoopModeEnum.Forward, LoopEnd = samples
        };
    }

    internal void SentryStep(Vector3 at, float rate, bool heavy) =>
        Emit(at + Vector3.Up * 0.08f, boots, heavy ? -3.5f : -16.5f,
            Mathf.Lerp(0.78f, 0.96f, rate) * (heavy ? 0.58f : 1), heavy ? 11 : 1.3f);

    internal void SentryHit(Vector3 at, float rate, bool playerHit = false) =>
        Emit(at, materials[(int)Surface.Timber], playerHit ? -2.8f : -6.5f,
            Mathf.Lerp(0.66f, 0.94f, rate), playerHit ? 7 : 5);

    internal void ChainRattle(Vector3 at, float speed, float rate)
    {
        float strength = Mathf.Clamp((speed - 1) / 6, 0, 1);
        Emit(at, casing, Mathf.Lerp(-21, -6, strength),
            Mathf.Lerp(0.65f, 0.93f, rate) * Mathf.Lerp(1.2f, 0.84f, strength), 1.4f + strength * 2);
    }

    internal void TruckImpact(Vector3 at, float speed, float rate) =>
        Emit(at, materials[(int)Surface.Steel], Mathf.Lerp(-15, -4, Mathf.Clamp(speed / 13, 0, 1)),
            Mathf.Lerp(0.60f, 0.83f, rate), 7);

    internal void Cascade(Vector3 at)
    {
        Emit(at, collapse, -3.7f, 1, 12);
        transientDuck = Mathf.Max(transientDuck, 4.4f);
    }

    internal void Fracture(Vector3 at, string material, float size, float rate)
    {
        Surface surface = MaterialOf(material);
        if (fractureCooldowns[(int)surface] > 0 || at.DistanceSquaredTo(listener) > 48 * 48) return;
        fractureCooldowns[(int)surface] = surface == Surface.Glass ? 0.11f : 0.135f;
        float weight = Mathf.Clamp((size - 0.35f) / 2.25f, 0, 1);
        float gain = surface == Surface.Glass ? -4.9f : Mathf.Lerp(-13.4f, -5.4f, weight);
        float pitch = Mathf.Lerp(0.76f, 1, rate) * Mathf.Lerp(1.05f, 0.82f, weight);
        Emit(at, materials[(int)surface], gain, pitch, surface == Surface.Glass ? 6 : 3 + weight);
    }

    internal void NominateContact(Vector3 at, string material, float strength)
    {
        if (strength < 0.83f) return;
        float distance = at.DistanceSquaredTo(listener);
        if (distance > 38 * 38) return;
        float rank = strength / (1 + 0.024f * distance);
        if (rank > contact.Rank) contact = new ContactSound(at, MaterialOf(material), strength, rank);
    }

    internal void EndPhysicsFrame(float delta, float rate)
    {
        contactCooldown = Mathf.Max(0, contactCooldown - delta);
        if (contact.Rank <= 0) return;
        contactCooldown = 0.087f;
        float weight = Mathf.Clamp((contact.Strength - 0.83f) / 7.6f, 0, 1);
        float pitch = Mathf.Lerp(0.75f, 1.01f, rate) * Mathf.Lerp(1.13f, 0.81f, weight);
        Emit(contact.Position, materials[(int)contact.Material], Mathf.Lerp(-21, -9, weight), pitch, 0.8f + weight);
        contact = default;
    }

    internal void ResetTransients()
    {
        foreach (AudioStreamPlayer3D voice in voices)
        {
            voice.Stop();
            voice.Stream = null;
        }
        Array.Clear(voicePriorities);
        Array.Clear(fractureCooldowns);
        report.Stop();
        body.Stop();
        reportTail.Stop();
        action.Stop();
        steps.Stop();
        focus.Stop();
        contact = default;
        contactCooldown = transientDuck = 0;
        slowed = false;
    }

    internal void Stop()
    {
        ResetTransients();
        foreach (AudioStreamPlayer player in new[] { report, body, reportTail, action, steps, focus, inside, outside, music, thunder })
        {
            player.Stop();
            player.Stream = null;
        }
    }

    private void Emit(Vector3 at, AudioStream sample, float gain, float pitch, float priority)
    {
        int slot = -1;
        float weakest = priority;
        for (int index = 0; index < voices.Length; index++)
        {
            if (!voices[index].Playing)
            {
                slot = index;
                break;
            }
            if (voicePriorities[index] >= weakest) continue;
            weakest = voicePriorities[index];
            slot = index;
        }
        if (slot < 0) return;
        AudioStreamPlayer3D player = voices[slot];
        player.Stop();
        player.GlobalPosition = at;
        player.Stream = sample;
        player.VolumeDb = gain;
        player.PitchScale = pitch;
        voicePriorities[slot] = priority;
        player.Play();
    }

    private static Surface MaterialOf(string material) => material switch
    {
        "Glass" => Surface.Glass,
        "Steel" => Surface.Steel,
        "Timber" or "Polymer" or "Cardboard" => Surface.Timber,
        _ => Surface.Concrete
    };

    private static float Openness(Vector3 position)
    {
        if (Faultline.UnderServiceRoof(position.X, position.Z) && position.Y < 5.25f)
            return Mathf.Lerp(1, 0.22f, Mathf.SmoothStep(0, 1, (position.X - 27.3f) / 5.4f));
        return Mathf.Max(Mathf.SmoothStep(0, 1, (-position.Z - 6) / 9.5f),
            Mathf.Max(Mathf.SmoothStep(0, 1, (Mathf.Abs(position.X) - 9.7f) / 3.0f),
                Mathf.SmoothStep(0, 1, (position.Z - 15.1f) / 3.2f)));
    }

    private static int Bus(string name, string send)
    {
        int index = AudioServer.GetBusIndex(name);
        if (index >= 0) return index;
        AudioServer.AddBus();
        index = AudioServer.BusCount - 1;
        AudioServer.SetBusName(index, name);
        AudioServer.SetBusSend(index, send);
        return index;
    }

    private static AudioStream Clip(string name) => GD.Load<AudioStream>($"res://assets/audio/{name}.wav");

    private static AudioStream Variants(string name, int count, float pitchSpread)
    {
        var stream = new AudioStreamRandomizer
        {
            PlaybackMode = AudioStreamRandomizer.PlaybackModeEnum.RandomNoRepeats, RandomPitchSemitones = pitchSpread
        };
        for (int index = 0; index < count; index++) stream.AddStream(index, Clip($"{name}-{index + 1}"), 1);
        return stream;
    }

    private static void Play(AudioStreamPlayer player, AudioStream sample, float gain, float pitch = 1)
    {
        player.Stop();
        player.Stream = sample;
        player.VolumeDb = gain;
        player.PitchScale = pitch;
        player.Play();
    }

    private static void StartRain(AudioStreamPlayer player, string name, float offset)
    {
        var loop = GD.Load<AudioStreamOggVorbis>($"res://assets/audio/{name}.ogg");
        loop.Loop = true;
        player.Stream = loop;
        player.VolumeDb = -35;
        player.Play(offset);
    }
}
