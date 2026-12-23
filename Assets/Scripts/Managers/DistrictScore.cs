using System.Collections.Generic;
using UnityEngine;

// Scene-local music layers share the district mixer and leave its playback position intact.
internal sealed class DistrictScore
{
    private enum Cue { District, Rain, Combat, HappyEnding, BadEnding, Credits, Silence }
    private readonly AudioSource[] sources = new AudioSource[(int)Cue.Silence];
    private readonly HashSet<EnemyCombatController> fighters = new();
    private readonly AudioClip districtClip;
    private readonly float volume;
    private Cue finale;
    private Cue current;

    internal DistrictScore(AudioSource district)
    {
        sources[0] = district;
        districtClip = district.clip;
        volume = district.volume;
    }

    internal void BeginFight(EnemyCombatController enemy) => fighters.Add(enemy);
    internal void EndFight(EnemyCombatController enemy) => fighters.Remove(enemy);
    internal void BeginEnding(bool good) => finale = good ? Cue.HappyEnding : Cue.BadEnding;
    internal void BeginCredits() => finale = Cue.Credits;
    internal void FadeOut() => finale = Cue.Silence;

    private Cue Select()
    {
        if (finale != Cue.District) return finale;
        // Mission 4 plays its briefing through the district source.
        if (sources[0].clip != districtClip) return Cue.District;
        if (fighters.Count > 0) return Cue.Combat;
        return DistrictTravelSession.Clock?.Rain > 0f ? Cue.Rain : Cue.District;
    }

    internal void Update()
    {
        if (AudioListener.pause || !sources[0]) return;
        Cue next = Select();
        if (current != next)
        {
            current = next;
            if (next != Cue.District && next != Cue.Silence)
            {
                var track = sources[(int)next];
                if (!track)
                {
                    track = sources[0].gameObject.AddComponent<AudioSource>();
                    sources[(int)next] = track;
                    track.playOnAwake = false;
                    track.outputAudioMixerGroup = sources[0].outputAudioMixerGroup;
                    track.volume = 0;
                    track.loop = next != Cue.Credits;
                    track.clip = Resources.Load<AudioClip>("Score/" + next);
                }
                if (!track.isPlaying) track.Play();
            }
        }

        float step = volume * Time.unscaledDeltaTime / (current == Cue.Silence ? 3f : .8f);
        for (int i = 0; i < sources.Length; i++)
        {
            var track = sources[i];
            if (!track) continue;
            float target = i == (int)current ? volume : 0;
            if (track.volume == target) continue;
            track.volume = Mathf.MoveTowards(track.volume, target, step);
            if (i != 0 && track.volume == 0) track.Stop();
        }
    }
}
