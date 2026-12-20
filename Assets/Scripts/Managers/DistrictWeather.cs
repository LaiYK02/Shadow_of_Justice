using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public sealed class DistrictWeather : MonoBehaviour
{
    private Light sun;
    private Material sky, rainMaterial;
    private MaterialPropertyBlock glow;
    private ParticleSystem drops;
    private float lastLighting = -1f;
    private double strikeAt;
    private Vector4 bolt;
    private DistrictClock Clock => DistrictTravelSession.Clock;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Register()
    {
        SceneManager.sceneLoaded -= Enter;
        SceneManager.sceneLoaded += Enter;
    }

    private static void Enter(Scene scene, LoadSceneMode mode)
    {
        if (scene.name is not ("CentralDistrict" or "OldTown" or "HarbourDistrict")) return;
        var root = new GameObject("Time and Weather");
        SceneManager.MoveGameObjectToScene(root, scene);
        root.AddComponent<DistrictWeather>().Setup(scene);
    }

    private void Setup(Scene scene)
    {
        glow = new MaterialPropertyBlock();
        sun = GameObject.Find("Directional Light").GetComponent<Light>();
        RenderSettings.sun = sun;
        sky = new Material(Resources.Load<Shader>("Weather/DistrictSky"));
        RenderSettings.skybox = sky;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fog = true;
        Transform quay = null;
        bool apronLit = false;
        foreach (var root in scene.GetRootGameObjects())
        foreach (var mesh in root.GetComponentsInChildren<MeshRenderer>())
        {
            string label = mesh.name;
            if (label.Contains("LED light diffuser"))
                AddLamp(mesh, mesh.bounds.center, 0, 27, 175);
            else if (label == "Architecture" && mesh.transform.parent.name.StartsWith("Heritage Lantern "))
            {
                // The lantern glass is the fourth submesh of the combined heritage model.
                var glass = mesh.GetComponent<MeshFilter>().sharedMesh.GetSubMesh(3);
                AddLamp(mesh, mesh.transform.TransformPoint(glass.bounds.center), 3, 15, 32);
            }
            else if (label == "Lamp Lens" && mesh.transform.parent.name == "Quay Lamp")
            {
                AddLamp(mesh, mesh.bounds.center, 0, 18, 55);
                if (mesh.transform.position.x < 0) quay = mesh.transform.parent;
                if (Mathf.Abs(mesh.transform.position.z - 34.5f) < 7f) apronLit = true;
            }
            else if (label.StartsWith("Jetty lamp diffuser"))
                AddLamp(mesh, mesh.bounds.center, 0, 12, 24);
        }
        // Fill the long gap opposite the loading yard, against the western curb.
        if (quay && !apronLit)
        {
            var pole = Instantiate(quay, new Vector3(-3.98f,.05f,34.5f), quay.rotation, quay.parent);
            pole.name = "Quay Lamp - Service Road";
            var lens = pole.Find("Lamp Lens").GetComponent<MeshRenderer>();
            AddLamp(lens, lens.bounds.center, 0, 18, 55);
        }
        CreateRain();
        Apply();
    }

    private void AddLamp(MeshRenderer lens, Vector3 position, int slot, float range, float power)
    {
        var lamp = new GameObject("Street light").AddComponent<Light>();
        lamp.transform.SetParent(transform, false);
        lamp.transform.position = position + Vector3.down * .24f;
        lamp.type = LightType.Point;
        lamp.shadows = LightShadows.None;
        lamp.range = range;
        lamp.color = new Color(1f,.83f,.59f);
        lights.Add(new Fixture { source = lamp, lens = lens, slot = slot, power = power });
    }

    private struct Fixture
    {
        public Light source;
        public MeshRenderer lens;
        public int slot;
        public float power;
    }

    private readonly List<Fixture> lights = new();

    private void SetLighting(float amount)
    {
        if (amount == lastLighting) return;
        lastLighting = amount;
        glow.SetColor("_EmissionColor", new Color(2f,1.55f,.9f)*amount);
        glow.SetColor("_BaseColor", Color.Lerp(new Color(.68f,.71f,.74f),new Color(4f,3f,1.6f),amount));
        foreach (var lamp in lights)
        {
            lamp.source.enabled = amount > 0;
            lamp.source.intensity = lamp.power * amount;
            lamp.lens.SetPropertyBlock(glow, lamp.slot);
        }
    }

    private void CreateRain()
    {
        var emitter = new GameObject("Rain");
        emitter.transform.SetParent(transform, false);
        drops = emitter.AddComponent<ParticleSystem>();
        drops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = drops.main;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 1.05f;
        main.startSize = new ParticleSystem.MinMaxCurve(.026f,.048f);
        main.startSpeed = 0;
        main.maxParticles = 4800;
        var shape = drops.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(33, .5f, 33);
        var speed = drops.velocityOverLifetime;
        speed.enabled = true;
        speed.space = ParticleSystemSimulationSpace.World;
        speed.x = Clock.heavy ? 3f : 1.2f;
        speed.y = -21f;
        speed.z = -.65f;
        var renderer = drops.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = .023f;
        renderer.lengthScale = 1;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        rainMaterial = new Material(Resources.Load<Shader>("Weather/Rain"));
        renderer.sharedMaterial = rainMaterial;
    }

    private void LateUpdate()
    {
        if (Time.deltaTime <= 0) return;
        Clock.Advance(Time.deltaTime);
        Apply();
    }

    private void Apply()
    {
        float time = (float)Clock.seconds;
        float angle = time * (2 * Mathf.PI / DistrictClock.Cycle);
        // +X east at 06:00, -X west at 18:00. A slight southerly tilt avoids a vertical noon.
        float elevation = Mathf.Sin(angle);
        var direction = new Vector3(Mathf.Cos(angle), elevation, -.23f * elevation).normalized;
        float day = Mathf.SmoothStep(0, 1, Mathf.InverseLerp(-.16f,.18f,elevation));
        float dusk = 1 - Mathf.SmoothStep(0, 1, Mathf.Abs(elevation) / .34f);
        float rain = Clock.Rain;
        float cover = rain * (Clock.heavy ? 1 : .72f);
        float flash = Lightning(rain);
        sun.transform.rotation = Quaternion.LookRotation(elevation >= 0 ? -direction : direction);
        sun.color = elevation < 0 ? new Color(.62f,.75f,1) :
            Color.Lerp(new Color(1,.97f,.91f), new Color(1,.61f,.32f), dusk);
        sun.intensity = Mathf.Lerp(.19f,1.08f,day) * (1 - .82f*cover) *
            Mathf.SmoothStep(0,1,Mathf.Abs(elevation)/.1f) + flash;
        RenderSettings.ambientSkyColor = Color.Lerp(new Color(.23f,.31f,.48f),new Color(.72f,.82f,1),day) * (1-.25f*cover);
        RenderSettings.ambientEquatorColor = Color.Lerp(new Color(.17f,.22f,.34f),new Color(.67f,.72f,.78f),day) * (1-.24f*cover) + Color.white * (flash*.32f);
        RenderSettings.ambientGroundColor = Color.Lerp(new Color(.11f,.13f,.2f),new Color(.43f,.42f,.41f),day);
        RenderSettings.reflectionIntensity = Mathf.Lerp(.12f,1,day);
        RenderSettings.fogColor = Color.Lerp(new Color(.12f,.18f,.28f),new Color(.78f,.86f,.94f),day) * (1-.22f*cover) + Color.white*(flash*.2f);
        RenderSettings.fogDensity = .002f + cover * cover * .018f;
        sky.SetVector("_SunDir", direction);
        sky.SetVector("_Weather",new Vector4(day,cover,flash,dusk));
        // Keep the cloud field moving through sunrise when the daily clock wraps.
        sky.SetFloat("_Clock", (Clock.day - 1) * DistrictClock.Cycle + time);
        sky.SetVector("_Bolt",bolt);
        SetLighting(Mathf.SmoothStep(0,1,-elevation/.085f));

        if (rain > 0 && Camera.main is Camera camera)
        {
            drops.transform.position = camera.transform.position + Vector3.up*12f +
                Vector3.ProjectOnPlane(camera.transform.forward, Vector3.up)*5f;
            var emission = drops.emission;
            emission.rateOverTime = (Clock.heavy ? 4400 : 1650) * rain;
            if (!drops.isPlaying)
            {
                var velocity = drops.velocityOverLifetime;
                velocity.x = Clock.heavy ? 3f : 1.2f;
                drops.Play();
            }
        }
        else if (drops.isPlaying) drops.Stop();
    }

    private float Lightning(float rain)
    {
        if (!Clock.heavy || rain < .8f)
        {
            strikeAt = 0;
            return 0;
        }
        double now = Clock.seconds;
        if (strikeAt == 0 || now > strikeAt + .55)
        {
            strikeAt = now + Random.Range(8f,19f);
            var axis = Random.insideUnitCircle.normalized;
            bolt = new Vector4(axis.x,axis.y,Random.value*90,0);
        }
        float t = (float)(now - strikeAt);
        if (t < 0) return 0;
        return Mathf.Exp(-t*11) + (t > .19f ? .42f*Mathf.Exp(-(t-.19f)*13) : 0);
    }

    private void OnDestroy()
    {
        Destroy(sky);
        Destroy(rainMaterial);
    }
}
