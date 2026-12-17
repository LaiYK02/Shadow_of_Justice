using UnityEngine;
using UnityEngine.UI;

internal static class PerfectBlockBurst
{
    internal static void Play(Transform player)
    {
        var sparks = new GameObject("Perfect block sparks").AddComponent<ParticleSystem>();
        sparks.transform.position = player.position + Vector3.up * 1.35f + player.forward * .5f;
        sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = sparks.main;
        main.loop = false;
        main.duration = .35f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(.18f, .36f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 5f);
        main.startSize = new ParticleSystem.MinMaxCurve(.025f, .055f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f,.65f,.14f), Color.white);
        main.gravityModifier = .65f;
        main.stopAction = ParticleSystemStopAction.Destroy;
        var emission = sparks.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 28) });
        var shape = sparks.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = .08f;
        var size = sparks.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1, AnimationCurve.Linear(0, 1, 1, 0));
        var renderer = sparks.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = Graphic.defaultGraphicMaterial;
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = .045f;
        renderer.lengthScale = 2;
        sparks.Play();
    }
}
