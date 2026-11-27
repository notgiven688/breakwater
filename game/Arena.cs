using Godot;
using Jitter2.Collision.Shapes;

namespace FaultlineDemo;

public partial class Faultline
{
    private const float DeckPitch = 3.8f;
    private const int DeckColumns = 9;
    private const int DeckRows = 11;
    private static readonly Vector3 DepotCenter = new(0, 2.6f, -0.8f);
    private static readonly Vector3 CameraHome = new(3, 4.75f, 17.7f);
    private static readonly Color LampAmber = new("#ffc885");
    private static readonly Color LampBlue = new("#80dbee");

    private StandardMaterial3D marker = null!, warning = null!, stencil = null!, lamp = null!;
    private ShaderMaterial hazard = null!;
    private Stock decking = null!, cladding = null!, timber = null!, shutters = null!;
    private ShaderMaterial warehouseSheet = null!;
    private DepotWeather? weather;

    private void CreatePresentation()
    {
        var sky = new ShaderMaterial { Shader = GD.Load<Shader>("res://horizon.gdshader") };
        sky.SetShaderParameter("harbor", GD.Load<Texture2D>("res://assets/depot/harbor-matte.webp"));
        bool highQuality = RenderingServer.GetCurrentRenderingMethod() == "forward_plus";
        if (highQuality && !smoke) GetViewport().UseTaa = true;
        AddChild(new WorldEnvironment
        {
            Environment = new Godot.Environment
            {
                BackgroundMode = Godot.Environment.BGMode.Sky,
                Sky = new Sky { SkyMaterial = sky, ProcessMode = Sky.ProcessModeEnum.Quality },
                AmbientLightSource = Godot.Environment.AmbientSource.Color,
                AmbientLightColor = new Color("#8ea9c2"),
                AmbientLightEnergy = 0.23f,
                TonemapMode = Godot.Environment.ToneMapper.Agx,
                TonemapExposure = 1.18f,
                SsaoEnabled = highQuality,
                SsaoRadius = 1.4f,
                SsaoIntensity = 1.35f,
                SsaoDetail = 0.58f,
                SsilEnabled = highQuality,
                SsilIntensity = 0.75f,
                SsrEnabled = highQuality,
                SsrMaxSteps = 84,
                SsrDepthTolerance = 0.32f,
                GlowEnabled = highQuality,
                GlowBlendMode = Godot.Environment.GlowBlendModeEnum.Screen,
                GlowIntensity = 0.61f,
                GlowHdrThreshold = 1.05f,
                FogEnabled = true,
                FogDensity = 0.010f,
                FogLightColor = new Color("#253946"),
                FogSkyAffect = 0,
                VolumetricFogEnabled = highQuality,
                VolumetricFogDensity = 0.012f,
                VolumetricFogAlbedo = new Color("#aac2d1"),
                VolumetricFogAnisotropy = 0.30f,
                VolumetricFogAmbientInject = 0.14f,
                VolumetricFogGIInject = 0,
                VolumetricFogLength = 46,
                VolumetricFogSkyAffect = 0.28f,
                VolumetricFogTemporalReprojectionAmount = 0.86f
            }
        });
        var moon = new DirectionalLight3D
        {
            Name = "Moon", Basis = Basis.LookingAt(MoonDirection, Vector3.Up), LightColor = MoonTint,
            LightEnergy = 0.36f, ShadowEnabled = true, DirectionalShadowMaxDistance = 60,
            LightVolumetricFogEnergy = 0.10f, Layers = 1 | ReflectionCaptureLayer
        };
        AddChild(moon);
        camera = new Camera3D { Current = true, Fov = 74, Near = 0.09f, Far = 430 };
        AddChild(camera);

        marker = Paint("#8bd9d7", 0.42f);
        warning = Paint("#bf8c46", 0.10f);
        stencil = Paint("#d1ddd7", 0.09f);
        lamp = Paint("#ffdda4", 4.5f);
        hazard = new ShaderMaterial { Shader = GD.Load<Shader>("res://caution_plate.gdshader") };
        Material stoneCut = Plain(new Color("#786653"), 0, 0.91f);
        Material steelCut = Plain(new Color("#a7a8a1"), 0.46f, 0.62f);
        concrete = new Stock("Concrete", Textured("garage_floor", "#b0ad9e", 0.61f, 0, 0.95f),
            stoneCut, new Color("#b7a898"), 1.45f, 5.2f, 9);
        decking = concrete with { Skin = WetConcrete() };
        cladding = new Stock("Steel", Textured("factory_wall", "#c0d0ca", 0.56f, 0.23f, 0.76f),
            steelCut, new Color("#a1c0be"), 1.45f, 6.5f, 8);
        const string zinc = "res://assets/depot/materials/corrugated_iron";
        warehouseSheet = new ShaderMaterial { Shader = GD.Load<Shader>("res://warehouse_sheet.gdshader") };
        warehouseSheet.SetShaderParameter("zinc_albedo", GD.Load<Texture2D>(zinc + "_diff_1k.jpg"));
        warehouseSheet.SetShaderParameter("zinc_normal", GD.Load<Texture2D>(zinc + "_nor_gl_1k.jpg"));
        warehouseSheet.SetShaderParameter("zinc_properties", GD.Load<Texture2D>(zinc + "_arm_1k.jpg"));
        steel = new Stock("Steel", PaintedSteel(),
            steelCut, new Color("#a6bec4"), 1.9f, 6.5f, 7);
        shutters = cladding with { Skin = Textured("corrugated_iron", "#586c78", 0.77f, 0.30f, 0.81f) };
        timber = new Stock("Timber", Textured("brown_planks_04", "#b8aca1", 1.09f, 0, 0.89f),
            Plain(new Color("#ab815a"), 0, 0.92f), new Color("#d6b58b"), 0.92f, 4.3f, 8);
        glass = new Stock("Glass",
            new ShaderMaterial { Shader = GD.Load<Shader>("res://depot_glass.gdshader") },
            Plain(new Color("#8bd3d4"), 0.19f, 0.31f), new Color("#93e4de"), 0.65f, 3.4f, 12);
        LoadFreightAssets();
        LoadDockyardAssets();
        LoadTruckAssets();
        LoadGrenadeMaterials();
        LoadWarehouseDetails();

        PrepareSentryVisuals();
        BuildBossWhiteout();
        if (smoke) return;
        if (highQuality)
        {
            motionBlur = new DepotMotionBlur();
            camera.Compositor = new Compositor { CompositorEffects = [motionBlur] };
        }
        weather = new DepotWeather { Moon = moon };
        AddChild(weather);
        audio = new DepotAudio();
        AddChild(audio);
        weather.ThunderArrived += audio.PlayThunder;
        if (highQuality)
        {
            AddChild(new FogVolume
            {
                Name = "Berth haze", Position = new Vector3(0, 1.4f, -17.8f), Size = new Vector3(27, 4.6f, 16),
                Material = new FogMaterial { Density = 0.024f, Albedo = new Color("#a9c3d7"), EdgeFade = 0.62f }
            });
            AddChild(new FogVolume
            {
                Name = "Waterline mist", Position = new Vector3((YardWest + YardEast) * 0.5f, 0.7f, YardWaterline),
                Size = new Vector3(YardEast - YardWest + 16, 5.7f, 34),
                Material = new FogMaterial { Density = 0.045f, Albedo = new Color("#849caf"), EdgeFade = 0.70f }
            });
        }
        effects = new ArenaEffects();
        AddChild(effects);
        var focusLayer = new CanvasLayer { Layer = 1 };
        AddChild(focusLayer);
        focusTint = new ShaderMaterial { Shader = GD.Load<Shader>("res://focus.gdshader") };
        var tint = new ColorRect { Material = focusTint, MouseFilter = Control.MouseFilterEnum.Ignore };
        focusLayer.AddChild(tint);
        tint.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        weapon = new RangeWeapon(this);
        var overlay = new CanvasLayer { Layer = 3 };
        AddChild(overlay);
        hud = new StatusDisplay();
        overlay.AddChild(hud);
        hud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        timingGraph = new PhysicsTimingGraph { Visible = showPhysicsTimings };
        overlay.AddChild(timingGraph);
        timingGraph.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        timingGraph.SetTreeView(startOnTreeTimings);
        AddPhysicsBuildWarning();
    }

    private static Material WetConcrete(string surface = "garage_floor", float scale = 0.53f)
    {
        var material = new ShaderMaterial { Shader = GD.Load<Shader>("res://wet_concrete.gdshader") };
        string path = $"res://assets/depot/materials/{surface}";
        material.SetShaderParameter("concrete", GD.Load<Texture2D>(path + "_diff_1k.jpg"));
        material.SetShaderParameter("normal_tex", GD.Load<Texture2D>(path + "_nor_gl_1k.jpg"));
        material.SetShaderParameter("properties", GD.Load<Texture2D>(path + "_arm_1k.jpg"));
        material.SetShaderParameter("tex_scale", scale);
        return material;
    }

    private static Material PaintedSteel() => new ShaderMaterial { Shader = GD.Load<Shader>("res://painted_steel.gdshader") };

    private static OrmMaterial3D Textured(string id, string tint, float tiles, float metal, float rough)
    {
        string path = $"res://assets/depot/materials/{id}";
        return new OrmMaterial3D
        {
            AlbedoColor = new Color(tint),
            AlbedoTexture = GD.Load<Texture2D>(path + "_diff_1k.jpg"),
            OrmTexture = GD.Load<Texture2D>(path + "_arm_1k.jpg"),
            NormalEnabled = true,
            NormalTexture = GD.Load<Texture2D>(path + "_nor_gl_1k.jpg"),
            NormalScale = id == "garage_floor" ? 0.68f : 0.78f,
            Uv1Scale = new Vector3(tiles, tiles, 1),
            Metallic = metal,
            Roughness = rough,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic
        };
    }

    private void ResetArena()
    {
        CancelBossReset();
        RebuildArena();
    }

    private void RebuildArena()
    {
        motionBlur?.ResetHistory();
        ClearReflectionProbes();
        if (GodotObject.IsInstanceValid(construction))
        {
            construction.Hide();
            construction.QueueFree();
        }
        ResetTrucks();
        ResetGrenades();
        ClearCurtain();
        ClearCargoNet();
        hangingChains.Clear();
        looseProps.Clear();
        world.Clear();
        pieces.Clear();
        debris.Clear();
        unsupported.Clear();
        impacts.Clear();
        hoistParts.Clear();
        effects?.ClearEffects();
        audio?.ResetTransients();
        construction = new Node3D { Name = "Freight depot" };
        AddChild(construction);
        loosePropRoot = new Node3D { Name = "Loose props" };
        construction.AddChild(loosePropRoot);
        clock = shake = 0;
        runElapsed = 0;
        runComplete = false;
        gameplayNotice = null;
        noticeUntil = 0;
        intact = fractures = originalFractures = released = deepestGeneration = totalShards = liveDebris = 0;
        cinematic = slow = collapseSpent = wipeSpent = false;
        showcaseAt = 1.05f;
        orbit = 0;
        status = "Clear the sentries";
        fractureRandom.Seed = 718130;
        ResetRange();
        timingGraph?.ResetHistory();
        yardSurvey = yardShowcase;
        cinematic = showcase || rangeShowcase || yardShowcase;
        if (cinematic)
            cameraPose = new Transform3D(Basis.Identity, CameraHome).LookingAt(DepotCenter, Vector3.Up);
        camera.Transform = cameraPose;
        camera.Fov = cinematic ? 62 : 74;

        customsFloor = BuildDeck();
        BuildShell();
        BuildFreight();
        BuildDockyard();
        BuildReflectionProbes();
        SpawnSentries();
        if (truckShowcase) SetTruckShowcaseStart();
        if (grenadeShowcase) SetGrenadeShowcaseStart();
        if (curtainShowcase || curtainSmoke) SetCurtainScenarioStart();
        originalTotal = intact;
    }

    private Scenery BuildDeck()
    {
        Scenery floor = FixedObject("Customs floor", new Vector3(0, -0.36f, 0), decking, tally: false, parent: construction);
        // Keep the concrete joints in the artwork and use one continuous collision surface.
        BoxCollider(floor, Vector3.Zero, new Vector3(DeckEdge * 2, 0.72f, DeckEnd * 2));
        Vector3 tileSize = new(DeckPitch - 0.024f, 0.72f, DeckPitch - 0.024f);
        for (int row = 0; row < DeckRows; row++)
        for (int column = 0; column < DeckColumns; column++)
        {
            Vector3 position = new((column - 4) * DeckPitch, 0, (row - 5) * DeckPitch);
            YardDetail(floor.Visual, position, tileSize, decking.Skin);
            if (column == 3 && row >= 2)
                YardDetail(floor.Visual, position + new Vector3(1.62f, 0.361f, 0), new Vector3(0.068f, 0.009f, 3.72f), warning, shadow: false);
            if (column == 5 && row >= 2)
                YardDetail(floor.Visual, position + new Vector3(-1.62f, 0.361f, 0), new Vector3(0.068f, 0.009f, 3.72f), warning, shadow: false);
            if ((column is 2 or 6) && row % 2 == 1)
                YardDetail(floor.Visual, position + new Vector3(0, 0.361f, 0), new Vector3(0.16f, 0.009f, 1.0f), marker, shadow: false);
        }
        YardLabel(floor.Visual, "CARGO INSPECTION", new Vector3(0, 0.367f, 3 * DeckPitch + 0.45f), 0.015f,
            new Color("#a5a08c"), new Vector3(-90, 0, 0));
        YardLabel(floor.Visual, "BERTH 04", new Vector3(0, 0.368f, -3 * DeckPitch), 0.023f,
            new Color("#b5b0a0"), new Vector3(-90, 0, 0));
        DetailDeck(floor.Visual);
        return floor;
    }

    private void BuildShell()
    {
        const float edge = 10.74f;
        float[] bays = [15.2f, 9.1f, 3, -3.1f, -9.2f, -15.3f];
        var port = new Piece[bays.Length];
        var starboard = new Piece[bays.Length];
        var rails = new Piece[bays.Length];
        for (int bay = 0; bay < bays.Length; bay++)
        {
            float z = bays[bay];
            port[bay] = Post(-edge, z, "West");
            starboard[bay] = Post(edge, z, "East");
            rails[bay] = Box($"Roof truss {bay + 1:00}", new Vector3(0, 6.55f, z),
                new Vector3(21.9f, 0.42f, 0.52f), steel);
            Attach(rails[bay], 2, port[bay], starboard[bay]);
            DetailRoofTruss(rails[bay], bay);
            for (int side = -1; side <= 1; side += 2)
            {
                Piece brace = Box("Roof knee brace", new Vector3(side * 9.55f, 5.76f, z),
                    new Vector3(2.66f, 0.24f, 0.30f), steel, angle: new Vector3(0, 0, side * -0.58f));
                Attach(brace, 2, rails[bay], side == -1 ? port[bay] : starboard[bay]);
                AddMark(brace, new Vector3(0, 0, 0.159f), new Vector3(2.44f, 0.045f, 0.019f), warning);
            }
            if (bay == 1)
            {
                Piece sign = Box("Inspection sign", new Vector3(0, 3.93f, z + 0.18f),
                    new Vector3(4.55f, 0.68f, 0.17f), steel);
                Attach(sign, 1, rails[bay]);
                AddMark(sign, new Vector3(0, 0, 0.087f), new Vector3(4.36f, 0.49f, 0.024f), steel.Cut);
                AddText(sign, "04", new Vector3(-1.64f, 0, 0.105f), 0.0112f, color: new Color("#fec985"));
                AddText(sign, "CUSTOMS", new Vector3(0.25f, 0, 0.105f), 0.0113f);
                AddMark(sign, new Vector3(-1.18f, 0, 0.109f), new Vector3(0.012f, 0.38f, 0.014f), warning);
                for (int side = -1; side <= 1; side += 2)
                {
                    AddMark(sign, new Vector3(side * 2.09f, 0.185f, 0.109f), new Vector3(0.038f, 0.038f, 0.021f), steel.Skin);
                    AddMark(sign, new Vector3(side * 2.09f, -0.185f, 0.109f), new Vector3(0.038f, 0.038f, 0.021f), steel.Skin);
                    Piece rod = Box("Sign hanger", new Vector3(side * 1.55f, 5.32f, z),
                        new Vector3(0.09f, 2.11f, 0.10f), steel);
                    Attach(rod, 1, rails[bay]);
                }
            }
            if (bay > 0)
            {
                float middle = (bays[bay - 1] + z) * 0.5f;
                for (int side = -1; side <= 1; side += 2)
                {
                    Piece[] columns = side == -1 ? port : starboard;
                    Piece foundation = Box("Outer masonry", new Vector3(side * (edge + 0.22f), 0.92f, middle),
                        new Vector3(0.42f, 1.84f, 5.61f), concrete);
                    Piece siding = WarehousePanel("Siding panel", new Vector3(side * (edge + 0.21f), 5.57f, middle),
                        new Vector3(0.23f, 1.66f, 5.59f), Vector3.Right);
                    Attach(siding, 2, columns[bay - 1], columns[bay]);
                    if (side < 0 && bay % 2 != 0 || side > 0 && bay == 5)
                    {
                        for (int frame = 0; frame < 3; frame++)
                        {
                            Piece pane = Box("Weathered window", new Vector3(side * (edge + 0.27f), 3.26f,
                                middle + (frame - 1) * 1.82f), new Vector3(0.13f, 2.55f, 1.76f), glass);
                            Attach(pane, 2, columns[bay - 1], foundation);
                            AddMark(pane, Vector3.Zero, new Vector3(0.165f, 0.058f, 1.74f), steel.Skin);
                        }
                    }
                    else
                    {
                        Piece wall = WarehousePanel("Corrugated bay wall", new Vector3(side * (edge + 0.24f), 3.3f, middle),
                            new Vector3(0.24f, 2.78f, 5.58f), Vector3.Right);
                        Attach(wall, 2, columns[bay - 1], foundation);
                    }
                }

                for (int strip = 0; strip < 4; strip++)
                {
                    bool skylight = (bay is 2 or 4) && strip == 2;
                    Vector3 center = new((strip - 1.5f) * 5.4f, 6.91f, middle);
                    Vector3 size = new(5.36f, 0.21f, 5.99f);
                    Piece roof = skylight ? Box("Roof panel", center, size, glass) :
                        WarehousePanel("Roof panel", center, size, Vector3.Up);
                    Attach(roof, 2, rails[bay - 1], rails[bay]);
                    if (skylight)
                    {
                        DetailRoofMonitor(roof);
                        AddRoofLighting(roof);
                    }
                    else if ((bay == 2 && strip == 0) || (bay == 4 && strip == 3))
                        DetailRoofVents(roof);
                }
            }
            if (bay is 0 or 2 or 4)
            {
                AddFixture(new Vector3(-5.3f, 6.05f, z - 0.13f), rails[bay], LampAmber);
                AddFixture(new Vector3(5.3f, 6.05f, z - 0.13f), rails[bay], LampBlue);
            }
            if (bay is 1 or 3 or 5) AddFixture(new Vector3(0, 6.13f, z + 0.18f), rails[bay], LampAmber);
            if (bay is 0 or 2)
                AddSconce(port[bay], new Vector3(-edge + 0.30f, 3.44f, z + 0.09f), 0.67f, Mathf.Pi * 0.5f, LampAmber);
        }

        for (int side = -1; side <= 1; side += 2)
        {
            Piece back = WarehousePanel("Dock bulkhead", new Vector3(side * 7.1f, 3.14f, -15.5f),
                new Vector3(6.55f, 6.25f, 0.29f), Vector3.Back);
            Attach(back, 1, side < 0 ? port[^1] : starboard[^1]);
            var divider = Box("Shutter guide", new Vector3(side * 3.67f, 2.1f, -15.51f),
                new Vector3(0.35f, 4.25f, 0.42f), steel);
            Attach(divider, 1, back);
            AddHazard(divider, 3.4f, 0.37f, 0.23f);
            AddSconce(back, new Vector3(side * 4.05f, 3.04f, -15.20f), 0.68f, 0, LampAmber);
        }
        Piece lintel = Box("Dock shutter housing", new Vector3(0, 5.60f, -15.55f),
            new Vector3(7.22f, 1.28f, 0.56f), steel);
        Attach(lintel, 1, rails[^1]);
        AddText(lintel, "BERTH 04    /    OPEN WATER", new Vector3(0, 0.04f, 0.295f), 0.0125f);
        AddMark(lintel, new Vector3(0, -0.35f, 0.296f), new Vector3(6.9f, 0.035f, 0.023f), marker);
        AddBerthLighting(lintel);
        for (int slat = 0; slat < 3; slat++)
        {
            Piece shutter = Box("Raised shutter", new Vector3(0, 4.58f - 0.30f * slat, -15.49f),
                        new Vector3(7.12f, 0.297f, 0.12f), shutters);
            Attach(shutter, 1, lintel);
        }
        BuildCatwalk(rails);
        BuildHangingChain("Customs hoist chain", rails[0].Visual, rails[0].Body,
            new Vector3(-6.15f, 5.52f, bays[0] + 0.30f), 18, 0.36f);
        collapseRoot = rails[2];
        hoistParts.Add(rails[3]);

        Piece Post(float x, float z, string side)
        {
            Piece foot = Box($"{side} pedestal", new Vector3(x, 0.32f, z), new Vector3(1.13f, 0.64f, 1.07f), concrete);
            Piece post = Box($"{side} steel stanchion", new Vector3(x, 3.54f, z),
                new Vector3(0.51f, 5.80f, 0.64f), steel);
            Attach(post, 1, foot);
            AddMark(post, new Vector3(Mathf.Sign(-x) * 0.261f, 0, 0), new Vector3(0.025f, 5.56f, 0.09f), stencil);
            AddHazard(foot, 0.48f, 0.76f, 0.541f);
            DetailColumn(post, Mathf.Sign(-x));
            return post;
        }
    }

    private Piece WarehousePanel(string name, Vector3 center, Vector3 size, Vector3 faceAxis)
    {
        // Fragments reuse this material and the parent panel's UV coordinates.
        var finish = (ShaderMaterial)warehouseSheet.Duplicate();
        finish.SetShaderParameter("face_axis", faceAxis);
        finish.SetShaderParameter("weather_offset", new Vector2(center.X + center.Z * 0.31f, center.Z + center.Y));
        return Box(name, center, size, cladding with { Skin = finish });
    }

    private void BuildCatwalk(Piece[] overhead)
    {
        for (int index = 0; index < 6; index++)
        {
            float z = 9.65f - index * 4.13f;
            Piece strut = Box("Mezzanine column", new Vector3(6.94f, 1.79f, z + 0.37f),
                new Vector3(0.29f, 3.58f, 0.29f), steel);
            Piece walk = Box("Mezzanine grating", new Vector3(8.48f, 3.72f, z),
                new Vector3(3.08f, 0.23f, 4.08f), steel);
            Attach(walk, 2, strut, overhead[Math.Min(index, overhead.Length - 1)]);
            Piece railing = Box("Mezzanine guard", new Vector3(6.98f, 4.16f, z),
                new Vector3(0.16f, 0.79f, 4.04f), glass);
            Attach(railing, 1, walk);
            DetailCatwalk(walk, railing);
            if (index is 1 or 3)
                AddFixture(new Vector3(7.97f, 3.44f, z + 0.25f), walk, LampBlue, 6.2f);
        }
    }

    private void AddFixture(Vector3 position, Piece parent, Color tint, float range = 10.5f)
    {
        Piece fixture = Box("Strip light", position, new Vector3(1.61f, 0.17f, 0.28f), steel);
        Attach(fixture, 1, parent);
        AddMark(fixture, new Vector3(0, -0.087f, 0), new Vector3(1.51f, 0.028f, 0.22f),
            tint == LampAmber ? lamp : marker);
        if (smoke) return;
        fixture.Visual.AddChild(new SpotLight3D
        {
            Position = new Vector3(0, -0.12f, 0), RotationDegrees = new Vector3(-90, 0, 0), LightColor = tint,
            LightEnergy = range > 8 ? 7.1f : 4.1f, SpotRange = range, SpotAngle = 47,
            SpotAttenuation = 0.85f, SpotAngleAttenuation = 0.77f, ShadowEnabled = range > 8,
            ShadowBias = 0.026f, ShadowNormalBias = 0.65f, ShadowBlur = 1.8f,
            LightVolumetricFogEnergy = range > 8 ? 0.45f : 0.15f
        });
        if (range > 8 && RenderingServer.GetCurrentRenderingMethod() != "forward_plus")
        {
            Material haze = DepotWeather.FixtureHaze(tint);
            for (int direction = 0; direction < 2; direction++)
            {
                fixture.Visual.AddChild(new MeshInstance3D
                {
                    Position = new Vector3(0, -2.02f, 0), RotationDegrees = new Vector3(0, direction * 90, 0),
                    Mesh = new QuadMesh { Size = new Vector2(4.7f, 4.0f) }, MaterialOverride = haze,
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
                });
            }
        }
    }

    private Piece Box(string title, Vector3 center, Vector3 size, Stock stock, bool anchor = true,
        Vector3 angle = default) => AddPiece(title, Hull.Box(size), new BoxShape(Physics(size)), stock,
        center, Basis.FromEuler(angle).GetRotationQuaternion(), anchor, 0, size.X * size.Y * size.Z);

    private void AddHazard(Piece piece, float height, float width, float z)
    {
        if (smoke) return;
        var paint = (ShaderMaterial)hazard.Duplicate();
        paint.SetShaderParameter("size", new Vector2(width, height));
        piece.Visual.AddChild(new MeshInstance3D
        {
            Position = new Vector3(0, 0, z), Mesh = new QuadMesh { Size = new Vector2(width, height) },
            MaterialOverride = paint, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    private static void AddMark(Piece piece, Vector3 offset, Vector3 size, Material material, Vector3 angle = default)
    {
        piece.Visual.AddChild(new MeshInstance3D
        {
            Position = offset, RotationDegrees = angle, Mesh = new BoxMesh { Size = size }, MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        });
    }

    private static void AddText(Piece piece, string title, Vector3 offset, float size,
        Vector3 angle = default, Color? color = null) => AddText(piece.Visual, title, offset, size, angle, color);

    private static void AddText(Node3D parent, string title, Vector3 offset, float size,
        Vector3 angle = default, Color? color = null)
    {
        parent.AddChild(new Label3D
        {
            Text = title, Position = offset, RotationDegrees = angle, Font = DepotTypography.Display, FontSize = 42, PixelSize = size,
            Modulate = color ?? new Color("#e2d9c8"), OutlineSize = 0
        });
    }

    private static StandardMaterial3D Plain(Color color, float metallic = 0, float rough = 0.76f) =>
        new() { AlbedoColor = color, Metallic = metallic, Roughness = rough };

    private static StandardMaterial3D Paint(string hex, float emission)
    {
        Color color = new(hex);
        return new StandardMaterial3D
        {
            AlbedoColor = color, EmissionEnabled = true, Emission = color,
            EmissionEnergyMultiplier = emission, Roughness = 0.71f
        };
    }
}
