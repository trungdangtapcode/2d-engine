using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using Veldrid;
using VDevice = Veldrid.GraphicsDevice;
using VTexture = Veldrid.Texture;

namespace Platformer.Graphics;

/// <summary>GPU-backed ordered sprite renderer. Owns the Veldrid device it receives.</summary>
internal sealed class VeldridSpriteRenderer : IDisposable
{
    private const int InitialVertexCapacity = 1024;
    private static readonly BlendStateDescription AlphaBlend = new(new RgbaFloat(0, 0, 0, 0),
        new BlendAttachmentDescription(true, BlendFactor.SourceAlpha, BlendFactor.InverseSourceAlpha,
            BlendFunction.Add, BlendFactor.One, BlendFactor.InverseSourceAlpha, BlendFunction.Add));

    private readonly VDevice _device;
    private readonly ResourceFactory _factory;
    private readonly ResourceLayout _layout;
    private readonly Shader _vertexShader;
    private readonly Shader _fragmentShader;
    private readonly Pipeline _pipeline;
    private readonly CommandList _commands;
    private readonly Guid _owner = Guid.NewGuid();
    private readonly Dictionary<int, TextureResources> _textures = new();
    private readonly List<SpriteVertex> _vertices = new(InitialVertexCapacity);
    private DeviceBuffer _verticesBuffer;
    private int _nextTextureId;
    private int _width;
    private int _height;
    private bool _disposed;

    public VeldridSpriteRenderer(VDevice device, int width, int height)
    {
        _device = device ?? throw new ArgumentNullException(nameof(device));
        if (device.BackendType is not (GraphicsBackend.Direct3D11 or GraphicsBackend.OpenGL))
            throw new NotSupportedException($"Only Direct3D 11 and OpenGL are supported, not {device.BackendType}.");
        if (device.MainSwapchain is null) throw new ArgumentException("A window swapchain is required.", nameof(device));
        _width = Math.Max(width, 1); _height = Math.Max(height, 1);
        _factory = device.ResourceFactory;
        ResourceLayout? layout = null; Shader? vertex = null; Shader? fragment = null;
        Pipeline? pipeline = null; CommandList? commands = null; DeviceBuffer? buffer = null;
        try
        {
            layout = _factory.CreateResourceLayout(new ResourceLayoutDescription(
                new ResourceLayoutElementDescription("Texture", ResourceKind.TextureReadOnly, ShaderStages.Fragment),
                new ResourceLayoutElementDescription("Sampler", ResourceKind.Sampler, ShaderStages.Fragment)));
            buffer = _factory.CreateBuffer(new BufferDescription(
                checked((uint)(InitialVertexCapacity * Marshal.SizeOf<SpriteVertex>())), BufferUsage.VertexBuffer));
            commands = _factory.CreateCommandList();
            vertex = CreateShader(ShaderStages.Vertex, VertexSource(device.BackendType));
            fragment = CreateShader(ShaderStages.Fragment, FragmentSource(device.BackendType));
            var vertexLayout = new VertexLayoutDescription(checked((uint)Marshal.SizeOf<SpriteVertex>()),
                new VertexElementDescription("Position", VertexElementSemantic.Position, VertexElementFormat.Float2, 0),
                new VertexElementDescription("UV", VertexElementSemantic.TextureCoordinate, VertexElementFormat.Float2, 8),
                new VertexElementDescription("Color", VertexElementSemantic.Color, VertexElementFormat.Float4, 16));
            var shaderSet = new ShaderSetDescription([vertexLayout], [vertex, fragment]);
            var pipelineDescription = new GraphicsPipelineDescription(AlphaBlend,
                DepthStencilStateDescription.DISABLED, RasterizerStateDescription.CULL_NONE,
                PrimitiveTopology.TriangleList, shaderSet, layout,
                device.MainSwapchain.Framebuffer.OutputDescription);
            pipeline = _factory.CreateGraphicsPipeline(pipelineDescription);
        }
        catch
        {
            pipeline?.Dispose(); commands?.Dispose(); buffer?.Dispose(); layout?.Dispose();
            fragment?.Dispose(); vertex?.Dispose(); device.Dispose();
            throw;
        }
        _layout = layout!; _vertexShader = vertex!; _fragmentShader = fragment!;
        _pipeline = pipeline!; _commands = commands!; _verticesBuffer = buffer!;
    }

    public string Name => _device.BackendType == GraphicsBackend.Direct3D11 ? "Direct3D 11" : "OpenGL";
    public string DeviceDescription => $"{_device.BackendType} {_device.ApiVersion} — {_device.DeviceName}";
    public int Width => _width;
    public int Height => _height;
    public Vector4 ClearColor { get; set; } = new(0.05f, 0.06f, 0.08f, 1);

    public TextureHandle CreateTexture(TextureData data)
    {
        ThrowIfDisposed(); data.Validate();
        VTexture? texture = null; TextureView? view = null; ResourceSet? nearest = null; ResourceSet? linear = null;
        try
        {
            texture = _factory.CreateTexture(TextureDescription.Texture2D((uint)data.Width, (uint)data.Height,
                1, 1, PixelFormat.R8G8B8A8UNorm, TextureUsage.Sampled));
            _device.UpdateTexture(texture, data.Pixels, 0, 0, 0, (uint)data.Width, (uint)data.Height, 1, 0, 0);
            view = _factory.CreateTextureView(texture);
            nearest = _factory.CreateResourceSet(new ResourceSetDescription(_layout, view, _device.PointSampler));
            linear = _factory.CreateResourceSet(new ResourceSetDescription(_layout, view, _device.LinearSampler));
            int id = checked(++_nextTextureId);
            _textures.Add(id, new(texture, view, nearest, linear));
            return new(_owner, id);
        }
        catch { linear?.Dispose(); nearest?.Dispose(); view?.Dispose(); texture?.Dispose(); throw; }
    }

    public void DestroyTexture(TextureHandle handle)
    {
        ThrowIfDisposed();
        TextureResources resources = GetTexture(handle);
        _textures.Remove(handle.Id);
        _device.DisposeWhenIdle(resources.Linear); _device.DisposeWhenIdle(resources.Nearest);
        _device.DisposeWhenIdle(resources.View); _device.DisposeWhenIdle(resources.Texture);
    }

    public void Resize(int width, int height)
    {
        ThrowIfDisposed();
        if (width <= 0 || height <= 0) return;
        if (_width == width && _height == height) return;
        _device.WaitForIdle();
        _device.ResizeMainWindow((uint)width, (uint)height);
        _width = width; _height = height;
    }

    public void Render(in Camera2D camera, ReadOnlySpan<SpriteDraw> sprites)
    {
        ThrowIfDisposed();
        if (!float.IsFinite(camera.Zoom) || camera.Zoom <= 0) throw new ArgumentOutOfRangeException(nameof(camera));
        EnsureCapacity(sprites.Length);
        _vertices.Clear();
        Span<SpriteVertex> quad = stackalloc SpriteVertex[SpriteGeometry.VerticesPerSprite];
        foreach (ref readonly SpriteDraw sprite in sprites)
        {
            _ = GetTexture(sprite.Texture);
            SpriteGeometry.WriteQuad(sprite, camera, _width, _height, quad);
            if (_device.IsClipSpaceYInverted)
                for (int i = 0; i < quad.Length; i++) quad[i].Position.Y *= -1;
            for (int i = 0; i < quad.Length; i++) _vertices.Add(quad[i]);
        }
        if (_vertices.Count > 0) _device.UpdateBuffer(_verticesBuffer, 0, CollectionsMarshal.AsSpan(_vertices));
        _commands.Begin();
        _commands.SetFramebuffer(_device.MainSwapchain!.Framebuffer);
        _commands.SetFullViewports();
        _commands.ClearColorTarget(0, new RgbaFloat(ClearColor.X, ClearColor.Y, ClearColor.Z, ClearColor.W));
        if (_vertices.Count > 0)
        {
            _commands.SetPipeline(_pipeline);
            _commands.SetVertexBuffer(0, _verticesBuffer);
            int index = 0;
            while (index < sprites.Length)
            {
                SpriteDraw first = sprites[index];
                int end = index + 1;
                while (end < sprites.Length && sprites[end].Texture == first.Texture && sprites[end].Sampling == first.Sampling) end++;
                TextureResources resources = GetTexture(first.Texture);
                _commands.SetGraphicsResourceSet(0, first.Sampling == TextureSampling.Linear ? resources.Linear : resources.Nearest);
                _commands.Draw(checked((uint)((end - index) * SpriteGeometry.VerticesPerSprite)), 1,
                    checked((uint)(index * SpriteGeometry.VerticesPerSprite)), 0);
                index = end;
            }
        }
        _commands.End();
        _device.SubmitCommands(_commands);
        _device.SwapBuffers(_device.MainSwapchain);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        foreach (TextureResources resource in _textures.Values)
        {
            _device.DisposeWhenIdle(resource.Linear); _device.DisposeWhenIdle(resource.Nearest);
            _device.DisposeWhenIdle(resource.View); _device.DisposeWhenIdle(resource.Texture);
        }
        _textures.Clear();
        _device.WaitForIdle();
        _pipeline.Dispose(); _fragmentShader.Dispose(); _vertexShader.Dispose();
        _commands.Dispose(); _verticesBuffer.Dispose(); _layout.Dispose(); _device.Dispose();
    }

    private void EnsureCapacity(int spriteCount)
    {
        int required = checked(spriteCount * SpriteGeometry.VerticesPerSprite);
        if (required <= _verticesBuffer.SizeInBytes / Marshal.SizeOf<SpriteVertex>()) return;
        int capacity = Math.Max(required, checked((int)(_verticesBuffer.SizeInBytes / Marshal.SizeOf<SpriteVertex>()) * 2));
        DeviceBuffer replacement = _factory.CreateBuffer(new BufferDescription(
            checked((uint)(capacity * Marshal.SizeOf<SpriteVertex>())), BufferUsage.VertexBuffer));
        _device.WaitForIdle(); _verticesBuffer.Dispose(); _verticesBuffer = replacement;
    }

    private TextureResources GetTexture(TextureHandle handle)
    {
        if (handle.Owner != _owner || !handle.IsValid || !_textures.TryGetValue(handle.Id, out TextureResources? resources))
            throw new ArgumentException("Texture handle is stale or belongs to another renderer.", nameof(handle));
        return resources;
    }

    private Shader CreateShader(ShaderStages stage, string source) =>
        _factory.CreateShader(new ShaderDescription(stage, Encoding.UTF8.GetBytes(source), "main"));

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);

    private static string VertexSource(GraphicsBackend backend) => backend == GraphicsBackend.Direct3D11
        ? "struct I{float2 p:POSITION0;float2 u:TEXCOORD0;float4 c:COLOR0;};struct O{float4 p:SV_Position;float2 u:TEXCOORD0;float4 c:COLOR0;};O main(I i){O o;o.p=float4(i.p,0,1);o.u=i.u;o.c=i.c;return o;}"
        : "#version 330 core\nlayout(location=0) in vec2 Position;layout(location=1) in vec2 UV;layout(location=2) in vec4 Color;out vec2 fsin_UV;out vec4 fsin_Color;void main(){gl_Position=vec4(Position,0,1);fsin_UV=UV;fsin_Color=Color;}";

    private static string FragmentSource(GraphicsBackend backend) => backend == GraphicsBackend.Direct3D11
        ? "Texture2D Texture:register(t0);SamplerState Sampler:register(s0);struct I{float4 p:SV_Position;float2 u:TEXCOORD0;float4 c:COLOR0;};float4 main(I i):SV_Target{float4 v=Texture.Sample(Sampler,i.u);return float4(v.rgb*i.c.rgb,v.a*i.c.a);}"
        : "#version 330 core\nuniform sampler2D Texture;in vec2 fsin_UV;in vec4 fsin_Color;out vec4 fsout_Color;void main(){vec4 v=texture(Texture,fsin_UV);fsout_Color=vec4(v.rgb*fsin_Color.rgb,v.a*fsin_Color.a);}";

    private sealed record TextureResources(VTexture Texture, TextureView View, ResourceSet Nearest, ResourceSet Linear);
}
