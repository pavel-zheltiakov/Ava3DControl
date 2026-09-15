using Ava3D.Diagnostics;
using System.Numerics;

namespace Ava3D.Demo.Scenes;

/// <summary>The reproducible Preview 13 material and interior-lighting fixture.</summary>
public sealed class PbrCalibrationScene : DemoScene
{
    public override string Title => "PBR calibration";
    public override string Summary => "A fixed interior, channel swatches and a repeatable camera path";
    public override string Notes => "Render at 960×540, 4 samples and exposure 1. AVA3D_PBR_VIEW selects " +
        "BaseColor, Normals, Roughness, Metallic, AmbientOcclusion, DirectLight, IndirectLight or " +
        "ShadowVisibility. AVA3D_PBR_AO=0 disables authored AO; AVA3D_PBR_MOTION=1 runs the 20-second path.";
    public override SceneLook Look => SceneLook.Studio;
    private static string? GltfFixture => Environment.GetEnvironmentVariable("AVA3D_GLTF_FIXTURE");
    private BoundingBox _fixtureBounds;
    private static bool BlendCheck => Environment.GetEnvironmentVariable("AVA3D_PBR_BLEND") == "1";
    public override Scene Build()
    {
        if (GltfFixture is { } fixture)
        {
            var model = GltfLoader.LoadModel(File.ReadAllBytes(fixture), Path.GetFileNameWithoutExtension(fixture));
            _fixtureBounds = model.Root.WorldBounds;
            model.Scene.ShadowsEnabled = false;
            model.Scene.Environment = EnvironmentLight.Studio(.5f);
            if (Enum.TryParse<MaterialDebugView>(Environment.GetEnvironmentVariable("AVA3D_PBR_VIEW"), true, out var view)) model.Scene.DebugView = view;
            return model.Scene;
        }
        if (BlendCheck) return BuildBlendCheck();
        var scene = PbrCalibration.Create(
            Enum.TryParse<MaterialDebugView>(Environment.GetEnvironmentVariable("AVA3D_PBR_VIEW"), true, out var mode)
                ? mode : MaterialDebugView.None, Environment.GetEnvironmentVariable("AVA3D_PBR_AO") != "0");
        if (int.TryParse(Environment.GetEnvironmentVariable("AVA3D_PBR_SHADOWS"), out var shadows))
            scene.MaxShadowedLights = shadows;
        if (Environment.GetEnvironmentVariable("AVA3D_PBR_POINT") == "1")
        {
            var spot = (SpotLight)scene.Lights[1];
            scene.Lights.Remove(spot);
            scene.Lights.Add(new PointLight
            {
                Position = spot.Position, Color = spot.Color, Intensity = spot.Intensity,
                Range = spot.Range, CastsShadows = true
            });
        }
        if (Enum.TryParse<ContactOcclusionQuality>(Environment.GetEnvironmentVariable("AVA3D_PBR_CONTACT"), true, out var contact))
            scene.ContactOcclusion = contact;
        if (Environment.GetEnvironmentVariable("AVA3D_PBR_HDR") == "1")
        {
            scene.LinearHdr = true;
            scene.BloomIntensity = 0.4f;
            scene.BloomRadius = 8f;
            scene.HdrBloomThreshold = 1f;
        }
        if (Environment.GetEnvironmentVariable("AVA3D_PBR_ENVIRONMENT") == "1")
            PbrCalibration.ConfigureHdrEnvironment(scene, Environment.GetEnvironmentVariable("AVA3D_PBR_PROBES") != "0",
                int.TryParse(Environment.GetEnvironmentVariable("AVA3D_PBR_REFLECTION_SIZE"), out var reflectionSize) ? reflectionSize : 128);
        return scene;
    }
    public override bool FramesItself => true;
    public override void Frame(Camera camera)
    {
        if (GltfFixture != null)
        {
            camera.FieldOfView = 40;
            camera.LookFrom(_fixtureBounds.Center + Vector3.UnitZ * 5, _fixtureBounds.Center);
            camera.Fit(_fixtureBounds, 1.1f);
            return;
        }
        if (!BlendCheck) { PbrCalibration.Frame(camera); return; }
        camera.FieldOfView = 45;
        camera.NearPlane = 0.1f;
        camera.FarPlane = 20;
        camera.LookFrom(new Vector3(0, 0, 5), Vector3.Zero);
    }

    private static Scene BuildBlendCheck()
    {
        var scene = new Scene { LinearHdr = true, Background = Avalonia.Media.Colors.Transparent,
            Environment = EnvironmentLight.None, ShadowsEnabled = false };
        scene.Lights.Clear();
        var panel = Primitives.Plane(2f, 2f).Transformed(Matrix4x4.CreateRotationX(MathF.PI / 2));
        scene.Children.Add(new MeshNode(panel, new Material { Unlit = true, BaseColor = new Vector4(0, 0, 1, 1) })
            { Position = new Vector3(-1.25f, 0, 0) });
        scene.Children.Add(new MeshNode(panel, new Material { Unlit = true, BaseColor = new Vector4(1, 0, 0, 0.5f),
            Blend = BlendMode.Alpha, DepthWrite = false }) { Position = new Vector3(-1.25f, 0, 0.02f) });
        scene.Children.Add(new MeshNode(panel, new Material { Unlit = true, BaseColor = new Vector4(0.5f, 0, 0.5f, 1) })
            { Position = new Vector3(1.25f, 0, 0) });
        var strip = Primitives.Plane(2f, 0.5f).Transformed(Matrix4x4.CreateRotationX(MathF.PI / 2));
        scene.Children.Add(new MeshNode(strip, new Material { Unlit = true, BaseColor = new Vector4(1, 0, 0, 0.5f),
            Blend = BlendMode.Alpha, DepthWrite = false }) { Position = new Vector3(0, -1.4f, 0) });
        return scene;
    }
    private static bool CameraMotion => Environment.GetEnvironmentVariable("AVA3D_PBR_MOTION") == "1";
    private static bool MovingCasters => Environment.GetEnvironmentVariable("AVA3D_PBR_MOVING_CASTERS") == "1";
    public override bool Animates => CameraMotion || MovingCasters;
    public override bool DrivesCamera => CameraMotion;
    public override void Update(Scene scene, Camera camera, double elapsed)
    {
        if (CameraMotion) PbrCalibration.Frame(camera, elapsed);
        if (!MovingCasters) return;
        var offset = MathF.Sin((float)elapsed) * 0.25f;
        foreach (var child in scene.Children)
            if (child.Name == "crate") child.Position = new Vector3(2.7f + offset, 0.55f, -0.8f);
        if (scene.Lights[1] is SpotLight spot) spot.Position = new Vector3(2.5f + offset, 3.3f, 0.5f);
        if (scene.Lights[1] is PointLight point) point.Position = new Vector3(2.5f + offset, 3.3f, 0.5f);
    }
}
