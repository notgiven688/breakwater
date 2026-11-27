using System.Runtime.InteropServices;
using Godot;

namespace FaultlineDemo;

internal sealed partial class DepotMotionBlur : CompositorEffect
{
    internal const float DefaultStrength = 0.70f;
    private const uint TileSize = 16;
    private const uint GroupSize = 8;
    private static readonly StringName BufferScope = new("breakwater_motion_blur");
    private static readonly StringName Snapshot = new("snapshot");
    private static readonly StringName TileMotion = new("tile_motion");

    private readonly RDShaderFile prepareFile = GD.Load<RDShaderFile>("res://motion_blur_prepare.glsl");
    private readonly RDShaderFile blurFile = GD.Load<RDShaderFile>("res://motion_blur.glsl");
    private RenderingDevice? device;
    private Rid prepareShader, blurShader, preparePipeline, blurPipeline, nearest;
    private Rid prepareSet, blurSet;
    private Rid lastColor, lastDepth, lastVelocity, lastSnapshot, lastTileMotion;
    private volatile float shutter;
    private Transform3D previousCamera;
    private float previousFov;
    private bool trackingCamera;

    public DepotMotionBlur()
    {
        EffectCallbackType = EffectCallbackTypeEnum.PostTransparent;
        AccessResolvedColor = true;
        AccessResolvedDepth = true;
        NeedsMotionVectors = true;
    }

    internal void Update(Camera3D camera, float delta, float simulationRate, float strength)
    {
        Transform3D pose = camera.GlobalTransform;
        float fov = camera.Fov;
        bool continuous = trackingCamera && delta is > 0 and < 0.080f &&
            pose.Origin.DistanceSquaredTo(previousCamera.Origin) < 2.56f &&
            pose.Basis.Z.Dot(previousCamera.Basis.Z) > 0.89f && Mathf.Abs(fov - previousFov) < 6;
        previousCamera = pose;
        previousFov = fov;
        trackingCamera = true;
        // Use a short exposure at both 60 Hz and high refresh rates.
        shutter = continuous ? Mathf.Min(0.85f, 0.0085f / delta) * strength *
            Mathf.Lerp(0.34f, 1, simulationRate) : 0;
    }

    internal void ResetHistory()
    {
        trackingCamera = false;
        shutter = 0;
    }

    internal void Release()
    {
        ResetHistory();
        Enabled = false;
        RenderingServer.CallOnRenderThread(Callable.From(FreeDeviceResources));
    }

    public override void _RenderCallback(int effectCallbackType, RenderData renderData)
    {
        float exposure = shutter;
        if (exposure <= 0 || renderData.GetRenderSceneBuffers() is not RenderSceneBuffersRD buffers) return;
        Vector2I size = buffers.GetInternalSize();
        if (size.X <= 0 || size.Y <= 0) return;
        if (device == null) PrepareDevice();
        if (device == null || !preparePipeline.IsValid || !blurPipeline.IsValid) return;

        uint views = buffers.GetViewCount();
        var tiles = new Vector2I((size.X + (int)TileSize - 1) / (int)TileSize, (size.Y + (int)TileSize - 1) / (int)TileSize);
        const uint usage = (uint)(RenderingDevice.TextureUsageBits.StorageBit | RenderingDevice.TextureUsageBits.SamplingBit);
        if (!buffers.HasTexture(BufferScope, Snapshot))
        {
            buffers.CreateTexture(BufferScope, Snapshot, RenderingDevice.DataFormat.R16G16B16A16Sfloat, usage,
                RenderingDevice.TextureSamples.Samples1, size, views, 1, true, false);
            buffers.CreateTexture(BufferScope, TileMotion, RenderingDevice.DataFormat.R16G16Sfloat, usage,
                RenderingDevice.TextureSamples.Samples1, tiles, views, 1, true, false);
        }

        Projection projection = renderData.GetRenderSceneData().GetCamProjection();
        Span<float> parameters = stackalloc float[]
        {
            size.X, size.Y, exposure, Mathf.Min(size.Y * 0.026f, 37),
            projection.GetZNear(), projection.GetZFar(), 0, 0
        };
        ReadOnlySpan<byte> constants = MemoryMarshal.AsBytes(parameters);
        for (uint view = 0; view < views; view++)
        {
            Rid color = buffers.GetColorLayer(view, false);
            Rid depth = buffers.GetDepthLayer(view, false);
            Rid velocity = buffers.GetVelocityLayer(view, false);
            Rid snapshot = buffers.GetTextureSlice(BufferScope, Snapshot, view, 0, 1, 1);
            Rid tileMotion = buffers.GetTextureSlice(BufferScope, TileMotion, view, 0, 1, 1);
            if (!color.IsValid || !depth.IsValid || !velocity.IsValid || !snapshot.IsValid || !tileMotion.IsValid) continue;
            BindBuffers(color, depth, velocity, snapshot, tileMotion);
            if (!prepareSet.IsValid || !blurSet.IsValid) continue;
            Dispatch(preparePipeline, prepareSet, constants, (uint)tiles.X, (uint)tiles.Y);
            Dispatch(blurPipeline, blurSet, constants, ((uint)size.X + GroupSize - 1) / GroupSize,
                ((uint)size.Y + GroupSize - 1) / GroupSize);
        }
    }

    private void PrepareDevice()
    {
        device = RenderingServer.GetRenderingDevice();
        if (device == null) return;
        using RDShaderSpirV prepareSpirV = prepareFile.GetSpirV();
        using RDShaderSpirV blurSpirV = blurFile.GetSpirV();
        prepareShader = device.ShaderCreateFromSpirV(prepareSpirV);
        blurShader = device.ShaderCreateFromSpirV(blurSpirV);
        if (!prepareShader.IsValid || !blurShader.IsValid) return;
        preparePipeline = device.ComputePipelineCreate(prepareShader);
        blurPipeline = device.ComputePipelineCreate(blurShader);
        using var sampler = new RDSamplerState();
        nearest = device.SamplerCreate(sampler);
    }

    private void BindBuffers(Rid color, Rid depth, Rid velocity, Rid snapshot, Rid tileMotion)
    {
        if (lastColor == color && lastDepth == depth && lastVelocity == velocity && lastSnapshot == snapshot &&
            lastTileMotion == tileMotion && prepareSet.IsValid && blurSet.IsValid) return;
        lastColor = color;
        lastDepth = depth;
        lastVelocity = velocity;
        lastSnapshot = snapshot;
        lastTileMotion = tileMotion;
        using RDUniform colorImage = ImageBinding(0, color);
        using RDUniform sourceImage = ImageBinding(1, snapshot);
        using RDUniform motionImage = ImageBinding(2, velocity);
        using RDUniform tilesImage = ImageBinding(3, tileMotion);
        using var depthSampler = new RDUniform { Binding = 4, UniformType = RenderingDevice.UniformType.SamplerWithTexture };
        depthSampler.AddId(nearest);
        depthSampler.AddId(depth);
        prepareSet = UniformSetCacheRD.GetCache(prepareShader, 0, [colorImage, sourceImage, motionImage, tilesImage]);
        blurSet = UniformSetCacheRD.GetCache(blurShader, 0, [colorImage, sourceImage, motionImage, tilesImage, depthSampler]);
    }

    private static RDUniform ImageBinding(int binding, Rid texture)
    {
        var uniform = new RDUniform { Binding = binding, UniformType = RenderingDevice.UniformType.Image };
        uniform.AddId(texture);
        return uniform;
    }

    private void Dispatch(Rid pipeline, Rid set, ReadOnlySpan<byte> constants, uint x, uint y)
    {
        long list = device!.ComputeListBegin();
        device.ComputeListBindComputePipeline(list, pipeline);
        device.ComputeListBindUniformSet(list, set, 0);
        device.ComputeListSetPushConstant(list, constants, (uint)constants.Length);
        device.ComputeListDispatch(list, x, y, 1);
        device.ComputeListEnd();
    }

    private void FreeDeviceResources()
    {
        if (device == null) return;
        if (prepareShader.IsValid) device.FreeRid(prepareShader);
        if (blurShader.IsValid) device.FreeRid(blurShader);
        if (nearest.IsValid) device.FreeRid(nearest);
        device = null;
    }
}
