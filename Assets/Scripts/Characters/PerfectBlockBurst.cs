using UnityEngine;
using UnityEngine.UI;

internal static class PerfectBlockBurst
{
    private enum Impact { Guard, PerfectBlock, DropKick }
    private static Material kickSparks;

    internal static void Play(Transform player) =>
        Burst(player.position + Vector3.up * 1.35f + player.forward * .5f, Impact.PerfectBlock);

    internal static void PlayGuard(Transform player) =>
        Burst(player.position + Vector3.up * 1.3f + player.forward * .42f, Impact.Guard);

    internal static void PlayImpact(Vector3 contact) => Burst(contact, Impact.DropKick);

    private static void Burst(Vector3 position, Impact impact)
    {
        bool kick = impact == Impact.DropKick;
        bool guard = impact == Impact.Guard;
        var sparks = new GameObject(guard ? "Guard sparks" : kick ? "Drop kick sparks" : "Perfect block sparks")
            .AddComponent<ParticleSystem>();
        sparks.transform.position = position;
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = sparks.main;
        main.loop = false;
        main.duration = .35f;
        main.startLifetime = guard ? new ParticleSystem.MinMaxCurve(.12f, .22f) : new ParticleSystem.MinMaxCurve(.18f, .36f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, kick ? 7f : 5f);
        main.startSize = new ParticleSystem.MinMaxCurve(.025f, .055f);
        main.startColor = new ParticleSystem.MinMaxGradient(kick ? new Color(.15f,.85f,1f) : new Color(1f,.65f,.14f), Color.white);
        main.gravityModifier = .65f;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var emission = sparks.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, guard ? 16 : kick ? 44 : 28) });
        var shape = sparks.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = guard ? .15f : .08f;
        var size = sparks.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
        var renderer = sparks.GetComponent<ParticleSystemRenderer>();
        if (kick && !kickSparks)
            kickSparks = new Material(Resources.Load<Shader>("Combat/KickSparks"));
        renderer.sharedMaterial = kick ? kickSparks : Graphic.defaultGraphicMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = .045f;
        renderer.lengthScale = 2;
        // Put the first streaks on screen during hit stop, before scaled time resumes.
        if (kick || guard)
            sparks.Simulate(guard ? .075f : .045f, true, true, false);
        sparks.Play();
    }
}
