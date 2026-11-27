using Godot;
using Jitter2.Dynamics;
using Jitter2.LinearMath;
using JitterDemo;
using Bone = JitterDemo.Mannequin.Bone;

namespace FaultlineDemo;

public partial class Faultline
{
    private readonly Transform3D[] sentryBind = new Transform3D[Mannequin.BoneCount];
    private readonly Transform3D[] sentryJointToParent = new Transform3D[Mannequin.BoneCount];
    private readonly Transform3D[] sentryBoneFromJoint = new Transform3D[Mannequin.BoneCount];
    private readonly TaperedCapsuleShape sentryFoot = Mannequin.CreateSegmentShape(Bone.FootLeft);
    private ArrayMesh[] sentryMeshes = [];
    private ArrayMesh colossusEyeMesh = null!;
    private ShaderMaterial? sentryWood;
    private Material sentryHardware = null!, sentryIdle = null!, sentryAlert = null!;

    private void PrepareSentryVisuals()
    {
        for (int index = 0; index < Mannequin.BoneCount; index++)
        {
            Bone bone = (Bone)index;
            (JVector position, JQuaternion orientation) = Mannequin.StandingFrame(bone);
            sentryBind[index] = new Transform3D(new Basis(View(orientation)), View(position));
            if (index == 0) continue;
            Vector3 pivot = View(Mannequin.JointOf(bone));
            sentryJointToParent[index] = sentryBind[(int)Mannequin.ParentOf(bone)].Inverse() *
                new Transform3D(Basis.Identity, pivot);
            sentryBoneFromJoint[index] = new Transform3D(Basis.Identity, -pivot) * sentryBind[index];
        }
        if (smoke) return;

        const string boards = "res://assets/depot/materials/brown_planks_04";
        sentryWood = new ShaderMaterial { Shader = GD.Load<Shader>("res://sentry_wood.gdshader") };
        sentryWood.SetShaderParameter("grain_albedo", GD.Load<Texture2D>(boards + "_diff_1k.jpg"));
        sentryWood.SetShaderParameter("grain_normal", GD.Load<Texture2D>(boards + "_nor_gl_1k.jpg"));
        sentryWood.SetShaderParameter("grain_properties", GD.Load<Texture2D>(boards + "_arm_1k.jpg"));
        sentryHardware = Plain(new Color("#273138"), 0.58f, 0.43f);
        sentryIdle = Paint("#ffc274", 1.65f);
        sentryAlert = Paint("#ff5c39", 3.25f);
        Material redLens = Paint("#f3152e", 2.9f);
        Material hotCore = Paint("#ff3b52", 2.0f);
        var eyes = new WarehouseMesh();
        for (int side = -1; side <= 1; side += 2)
        {
            Vector3 lens = new(side * 0.029f, 0, 0);
            Vector3 rake = new(0, 0, side * 0.18f);
            eyes.Box(lens, new Vector3(0.037f, 0.018f, 0.008f), redLens, rake);
            eyes.Box(lens + Vector3.Back * 0.0045f, new Vector3(0.024f, 0.007f, 0.003f), hotCore, rake);
        }
        colossusEyeMesh = eyes.Commit();
        var geometry = Mannequin.BuildGeometry();
        var remap = new int[geometry.Vertices.Length];
        sentryMeshes = new ArrayMesh[Mannequin.BoneCount];
        for (int bone = 0; bone < sentryMeshes.Length; bone++)
        {
            using var surface = new SurfaceTool();
            surface.Begin(Mesh.PrimitiveType.Triangles);
            surface.SetMaterial(sentryWood);
            Vector2 grainSeed = new((bone * 7 % Mannequin.BoneCount) / (Mannequin.BoneCount - 1.0f), 0);
            int local = 0;
            for (int index = 0; index < geometry.Vertices.Length; index++)
            {
                if (geometry.Bones[index] != bone) continue;
                MannequinVertex vertex = geometry.Vertices[index];
                remap[index] = local++;
                surface.SetNormal(View(vertex.Normal));
                surface.SetUV(new Vector2(vertex.U, vertex.V));
                surface.SetUV2(grainSeed);
                surface.AddVertex(View(vertex.Position));
            }
            for (int index = 0; index < geometry.Indices.Length; index += 3)
            {
                int first = geometry.Indices[index];
                if (geometry.Bones[first] != bone) continue;
                surface.AddIndex(remap[first]);
                surface.AddIndex(remap[geometry.Indices[index + 2]]);
                surface.AddIndex(remap[geometry.Indices[index + 1]]);
            }
            sentryMeshes[bone] = surface.Commit();
        }
    }

    private void ReleaseSentryTextures()
    {
        if (sentryWood == null) return;
        sentryWood.SetShaderParameter("grain_albedo", default);
        sentryWood.SetShaderParameter("grain_normal", default);
        sentryWood.SetShaderParameter("grain_properties", default);
    }

    private void BuildSentryVisual(Guard guard)
    {
        if (smoke) return;
        guard.Visual = new Node3D { Name = guard.Label };
        construction.AddChild(guard.Visual);
        guard.Bones = new Node3D[Mannequin.BoneCount];
        for (int index = 0; index < guard.Bones.Length; index++)
        {
            var node = new MeshInstance3D { Name = ((Bone)index).ToString(), Mesh = sentryMeshes[index] };
            guard.Bones[index] = node;
            guard.Visual.AddChild(node);
        }

        MetalDetail(Bone.Head, new Vector3(0, 1.643f, 0.085f), new Vector3(0.127f, 0.047f, 0.031f), sentryHardware);
        Vector3 eyeCenter = new(0, 1.644f, 0.106f);
        if (guard.IsBoss)
        {
            guard.Eye = MountDetail(Bone.Head, eyeCenter, colossusEyeMesh);
            guard.Eye.Name = "Red eyes";
            guard.Eye.AddChild(new OmniLight3D
            {
                Name = "Red eye spill", Position = Vector3.Back * 0.026f,
                LightColor = new Color("#ff2037"), LightEnergy = 0.60f, OmniRange = 0.9f,
                OmniAttenuation = 1.4f, LightVolumetricFogEnergy = 0
            });
        }
        else guard.Eye = MetalDetail(Bone.Head, eyeCenter, new Vector3(0.092f, 0.012f, 0.009f), sentryIdle);
        MetalDetail(Bone.Chest, new Vector3(0, 1.273f, 0.083f), new Vector3(0.171f, 0.133f, 0.035f), sentryHardware);
        guard.Badge = MetalDetail(Bone.Chest, new Vector3(0, 1.301f, 0.104f),
            new Vector3(0.109f, 0.0125f, 0.012f), sentryIdle);
        for (int side = -1; side <= 1; side += 2)
        {
            Bone arm = side == 1 ? Bone.UpperArmLeft : Bone.UpperArmRight;
            MetalDetail(arm, new Vector3(side * 0.221f, 1.315f, 0.037f),
                new Vector3(0.079f, 0.051f, 0.047f), sentryHardware);
        }

        MeshInstance3D MetalDetail(Bone bone, Vector3 position, Vector3 size, Material ink) =>
            MountDetail(bone, position, new BoxMesh { Size = size }, ink);

        MeshInstance3D MountDetail(Bone bone, Vector3 position, Mesh mesh, Material? ink = null)
        {
            Transform3D frame = sentryBind[(int)bone].Inverse() * new Transform3D(Basis.Identity, position);
            var node = new MeshInstance3D
            {
                Transform = frame, Mesh = mesh, MaterialOverride = ink,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
            };
            guard.Bones[(int)bone].AddChild(node);
            return node;
        }
    }

    private void PoseSentry(Guard guard, float dt)
    {
        float speed = new Vector2(guard.Velocity.X, guard.Velocity.Z).Length();
        guard.GaitWeight = Mathf.MoveToward(guard.GaitWeight, Mathf.Clamp(speed / 2.55f, 0, 1), dt * 7);
        guard.AlertPose = Mathf.MoveToward(guard.AlertPose, guard.Chasing ? 1 : 0, dt * 5);
        float stride = Mathf.Sin(guard.Gait);
        float lift = Mathf.Cos(guard.Gait);
        float awake = guard.AlertPose;
        float attackPhase = 1 - guard.Windup / guard.WindupDuration;
        float windup = guard.Windup > 0 ? Mathf.SmoothStep(0.05f, 0.55f, attackPhase) *
            (1 - Mathf.SmoothStep(0.57f, 0.98f, attackPhase)) : 0;
        float strike = guard.Windup > 0 ? Mathf.SmoothStep(0.60f, 1, attackPhase) :
            Mathf.SmoothStep(GuardAttackCooldown - 0.28f, GuardAttackCooldown, guard.Cooldown);
        float brace = Mathf.Max(windup, strike);
        float motion = guard.GaitWeight * (1 - brace);
        Basis body = new Basis(Vector3.Up, guard.Yaw).Scaled(Vector3.One * guard.Scale);
        var root = new Transform3D(body, guard.Feet);
        for (int index = 0; index < guard.Pose.Length; index++)
        {
            Bone bone = (Bone)index;
            Transform3D old = guard.Pose[index];
            if (index == 0)
            {
                guard.Pose[index] = root * sentryBind[index];
            }
            else
            {
                float side = (int)bone is >= (int)Bone.UpperArmRight and <= (int)Bone.HandRight ||
                    (int)bone >= (int)Bone.ThighRight ? -1 : 1;
                float step = stride * side;
                float footLift = Mathf.Max(0, -lift * side);
                Vector3 angle = bone switch
                {
                    Bone.Chest => new(0.09f * awake + strike * 0.15f, stride * motion * 0.048f + windup * 0.23f - strike * 0.20f, 0),
                    Bone.Head => new(-awake * 0.08f - strike * 0.15f, -windup * 0.16f + strike * 0.15f, 0),
                    Bone.UpperArmRight => new(-0.12f * awake - step * motion * 0.29f + windup * 0.34f - strike * 1.12f,
                        windup * 0.12f, -0.055f - windup * 0.12f),
                    Bone.UpperArmLeft => new(-0.12f * awake - step * motion * 0.29f - brace * 0.14f, -brace * 0.12f, 0.055f),
                    Bone.ForearmRight => new(-0.20f - windup * 0.94f - Mathf.Max(0, step) * motion * 0.12f, 0, 0),
                    Bone.ForearmLeft => new(-0.20f - brace * 0.38f - Mathf.Max(0, step) * motion * 0.12f, 0, 0),
                    Bone.ThighLeft or Bone.ThighRight => new(step * motion * 0.36f - side * brace * 0.09f, 0, side * 0.025f),
                    Bone.ShinLeft or Bone.ShinRight => new(footLift * motion * 0.44f + brace * 0.09f, 0, 0),
                    Bone.FootLeft or Bone.FootRight => new(-footLift * motion * 0.24f - brace * 0.07f, 0, 0),
                    _ => Vector3.Zero
                };
                int parent = (int)Mannequin.ParentOf(bone);
                guard.Pose[index] = guard.Pose[parent] * sentryJointToParent[index] *
                    new Transform3D(Basis.FromEuler(angle), Vector3.Zero) * sentryBoneFromJoint[index];
            }
            if (dt <= 0) continue;
            guard.BoneVelocity[index] = guard.Pose[index].Origin - old.Origin;
            var rotation = SentryRotation(guard, guard.Pose[index]) * SentryRotation(guard, old).Inverse();
            var spin = new Vector3(rotation.X, rotation.Y, rotation.Z) * (2 * Mathf.Sign(rotation.W) / dt);
            guard.BoneSpin[index] = spin.LimitLength(12);
        }

        // Keep the supporting foot on the deck using the same silhouette as the physics body.
        float floor = Mathf.Min(FootBottom(Bone.FootLeft), FootBottom(Bone.FootRight));
        Vector3 adjustment = Vector3.Up * (guard.Feet.Y - floor);
        for (int index = 0; index < guard.Pose.Length; index++)
        {
            guard.Pose[index].Origin += adjustment;
            if (dt > 0) guard.BoneVelocity[index] = ((guard.BoneVelocity[index] + adjustment) / dt).LimitLength(6.5f);
        }

        float FootBottom(Bone bone)
        {
            Transform3D foot = guard.Pose[(int)bone];
            sentryFoot.SupportMap(Physics(foot.Basis.Transposed() * Vector3.Down), out JVector point);
            return (foot * View(point)).Y;
        }
    }

    private static Quaternion SentryRotation(Guard guard, Transform3D pose) =>
        (guard.IsBoss ? pose.Basis.Orthonormalized() : pose.Basis).GetRotationQuaternion();

    private void PresentSentries()
    {
        foreach (Guard guard in guards)
        {
            if (guard.Bones == null) continue;
            if (guard.Remains is { } bodies)
            {
                for (int index = 0; index < guard.Bones.Length; index++)
                {
                    RigidBody body = bodies[index];
                    if (!body.IsValid) continue;
                    var basis = new Basis(View(body.Orientation)).Scaled(Vector3.One * guard.Scale);
                    guard.Bones[index].Transform = new Transform3D(basis, View(body.Position));
                    if (body.IsActive && (index == (int)Bone.Head || index == (int)Bone.Pelvis))
                        effects?.Motion.Track(body, 9.5f);
                }
            }
            else if (guard.Alive)
            {
                for (int index = 0; index < guard.Bones.Length; index++)
                    guard.Bones[index].Transform = guard.Pose[index];
                if (!guard.IsBoss) guard.Eye!.MaterialOverride = guard.Chasing ? sentryAlert : sentryIdle;
            }
        }
    }
}
