using Godot;
using Jitter2.Collision.Shapes;
using Jitter2.Dynamics;

namespace FaultlineDemo;

public partial class Faultline
{
    private Material truckGlass = null!, truckLens = null!, truckTrim = null!, truckTail = null!, truckSafetyStripe = null!;
    private Material[] truckPaint = [];
    private AudioStream? truckEngine;

    private void LoadTruckAssets()
    {
        truckGlass = new ShaderMaterial { Shader = GD.Load<Shader>("res://vehicle_glass.gdshader") };
        truckLens = Plain(new Color("#65777c"), 0.29f, 0.18f);
        truckTrim = Plain(new Color("#26363d"), 0.42f, 0.55f);
        truckTail = Paint("#ff4330", 3.3f);
        var stripes = (ShaderMaterial)hazard.Duplicate();
        stripes.SetShaderParameter("size", new Vector2(1.12f, 0.14f));
        truckSafetyStripe = stripes;
        truckPaint = [CabPaint(new Vector3(0.51f, 0.135f, 0.026f)), CabPaint(new Vector3(0.045f, 0.20f, 0.33f))];
        if (smoke) return;
        var sample = GD.Load<AudioStreamWav>("res://assets/audio/truck-diesel.wav");
        sample.LoopMode = AudioStreamWav.LoopModeEnum.Forward;
        sample.LoopEnd = (int)Math.Round(sample.GetLength() * sample.MixRate);
        truckEngine = sample;

        static Material CabPaint(Vector3 color)
        {
            var material = (ShaderMaterial)PaintedSteel();
            material.SetShaderParameter("paint_base", color);
            material.SetShaderParameter("enamel", 0.93f);
            return material;
        }
    }

    private void BuildTruckBody(Truck truck, Material paint)
    {
        Collider(new(0, 0.78f, 0.12f), new(1.90f, 0.48f, 4.17f));
        Collider(new(0, 1.28f, -0.99f), new(1.95f, 0.75f, 1.76f));
        Collider(new(0, 2.03f, -0.98f), new(1.89f, 0.84f, 1.62f));
        Collider(new(0, 2.53f, -0.99f), new(2.05f, 0.19f, 1.78f));
        Collider(new(0, 0.71f, -2.02f), new(2.18f, 0.32f, 0.41f));
        Collider(new(0, 0.85f, 2.12f), new(2.12f, 0.27f, 0.39f));
        Collider(new(0, 1.12f, 1.01f), new(1.92f, 0.25f, 1.94f));
        if (smoke) return;

        var shell = new Node3D { Position = Vector3.Down * TruckCenterHeight };
        truck.Visual.AddChild(shell);
        BuildCoachwork(shell, truck.Number, paint);
        foreach (TruckWheel wheel in truck.Wheels)
        {
            wheel.Visual = new Node3D();
            truck.Visual.AddChild(wheel.Visual);
            AddTruckWheel(wheel.Visual, Mathf.Sign(wheel.Mount.X));
        }

        var lights = new Node3D { Visible = false };
        shell.AddChild(lights);
        truck.ActiveLights = lights;
        for (int side = -1; side <= 1; side += 2)
        {
            YardDetail(lights, new Vector3(side * 0.78f, 0.901f, -2.242f), new Vector3(0.30f, 0.076f, 0.018f), lamp);
            YardDetail(lights, new Vector3(side * 0.82f, 0.89f, 2.35f), new Vector3(0.26f, 0.088f, 0.023f), truckTail);
            var beam = new SpotLight3D
            {
                Position = new Vector3(side * 0.81f, 0.87f, -2.33f), RotationDegrees = new Vector3(-5, -side * 4, 0),
                SpotRange = 20, SpotAngle = 34, SpotAttenuation = 0.8f, LightEnergy = 4.8f,
                LightColor = new Color("#e8f5ff"), LightVolumetricFogEnergy = 0.38f,
                ShadowEnabled = side < 0
            };
            lights.AddChild(beam);
        }
        YardDetail(lights, new Vector3(0, 2.744f, -0.65f), new Vector3(0.59f, 0.09f, 0.15f), warmBeacon);
        lights.AddChild(new OmniLight3D
        {
            Position = new Vector3(0, 2.80f, -0.78f), LightColor = LampAmber,
            LightEnergy = 1.25f, OmniRange = 3.7f, LightVolumetricFogEnergy = 0.13f
        });

        truck.Engine = new AudioStreamPlayer3D
        {
            Name = "Diesel engine", Stream = truckEngine, Position = new Vector3(0, 0.03f, -1.6f),
            Bus = "Breakwater", UnitSize = 8, MaxDistance = 42, VolumeDb = -11,
            AttenuationFilterCutoffHz = 4200, AttenuationFilterDb = -14
        };
        truck.Visual.AddChild(truck.Engine);

        void Collider(Vector3 at, Vector3 size) =>
            truck.Body.AddShape(new TransformedShape(new BoxShape(Physics(size)),
                Physics(at - Vector3.Up * TruckCenterHeight)), MassInertiaUpdateMode.Preserve);
    }

    private void PresentTrucks(float dt)
    {
        foreach (Truck truck in trucks)
        {
            truck.Visual.Transform = truck.Frame;
            foreach (TruckWheel wheel in truck.Wheels)
            {
                if (wheel.Visual == null) continue;
                wheel.Visual.Position = wheel.Mount - Vector3.Up * wheel.Drop;
                wheel.Visual.Basis = new Basis(Vector3.Up, wheel.Front ? truck.Steer : 0) * new Basis(Vector3.Right, wheel.Spin);
            }
            if (truck != driving || truck.Engine == null) continue;
            float motion = Mathf.Clamp(Mathf.Abs(truck.ForwardSpeed) / 15.8f, 0, 1);
            float power = Mathf.Abs(truck.Throttle);
            float pitch = (0.83f + motion * 0.65f + power * 0.19f) * Mathf.Lerp(0.68f, 1, simulationRate);
            float blend = 1 - Mathf.Exp(-dt * 6.2f);
            truck.Engine.PitchScale = Mathf.Lerp(truck.Engine.PitchScale, pitch, blend);
            truck.Engine.VolumeDb = Mathf.Lerp(truck.Engine.VolumeDb, -17 + 7.8f * power + 2.5f * motion, blend);
        }
    }
}
