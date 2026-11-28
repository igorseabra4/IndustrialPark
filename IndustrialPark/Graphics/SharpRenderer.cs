using IndustrialPark.ArchiveEditors;
using IndustrialPark.Assets;
using IndustrialPark.Gizmos;
using IndustrialPark.Sdl;
using IndustrialPark.RenderData;
using IndustrialPark.SoundUtility;
using SDL3;
using SharpDX;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace IndustrialPark;

public class SharpRenderer : IDisposable
{
    private bool disposed;

    public SharpDevice device;
    public SharpCamera Camera = new SharpCamera();
    public SharpFPS sharpFPS;

    public AssetRenderer Assets = new AssetRenderer();

    public SharpRenderer(Control control, GraphicsBackend backend = GraphicsBackend.Automatic)
    {
#if !DEBUG
        try
        {
#endif
            device = new SharpDevice(control, false, backend);
#if !DEBUG
    }
        catch (GraphicsBackendException)
        {
            throw;
        }
        catch (Exception e)
        {
            throw new InvalidOperationException("Error setting up SDL renderer.", e);
        }
#endif

        try
        {
            LoadModels();
            sharpFPS = new SharpFPS();
            Camera.AspectRatio = (float)control.ClientSize.Width / control.ClientSize.Height;
            Camera.Reset();
            ResetColors();
            LoadTexture();
        }
        catch
        {
            DisposeModels();
            whiteDefault?.Dispose();
            arrowDefault?.Dispose();
            device.Dispose();
            throw;
        }
    }

    private readonly SdlUniformBuffer<DefaultRenderData> basicBuffer = new();
    private readonly SdlUniformBuffer<UvAnimRenderData> tintedBuffer = new();
    private readonly SdlRawUniformBuffer<FogLightRenderData> fogLightBuffer = new();
    private readonly SdlUniformBuffer<OutlineRenderData> outlineBuffer = new();
    private readonly SdlRawUniformBuffer<JspRenderData> jspBuffer = new();

    public bool showSelectionOutline = true;
    /// <summary>
    /// True while selected assets are being drawn into the selection mask, so they can skip drawing extras (e.g. debug bounding boxes) that shouldn't be outlined
    /// </summary>
    public bool isDrawingSelectionMask { get; private set; }
    public int selectionOutlineThickness = 2;

    public void UseBasicShader(DefaultRenderData data)
    {
        basicBuffer.Update(data);
        device.UseShader("Basic", ShaderSources.Basic, SdlVertexLayout.Position3, basicBuffer);
    }

    public void UseTintedShader(UvAnimRenderData data)
    {
        tintedBuffer.Update(data);
        device.UseShader("Tinted", ShaderSources.Tinted, SdlVertexLayout.Position4ColorUv, tintedBuffer, true);
    }

    public void UseFogLightShader(FogLightRenderData data)
    {
        fogLightBuffer.Update(data);
        device.UseShader("FogLight", ShaderSources.FogLight, SdlVertexLayout.Position4ColorUvNormal, fogLightBuffer, true);
    }

    public void UseJspShader(JspRenderData data)
    {
        jspBuffer.Update(data);
        device.UseShader("JSP", ShaderSources.JSP, SdlVertexLayout.Position4ColorUv, jspBuffer, true);
    }

    /// <summary>
    /// Draws the selected assets into an offscreen mask, then draws an outline around the mask onto the back buffer.
    /// </summary>
    private void DrawSelectionOutline(IEnumerable<IRenderableAsset> assets)
    {
        if (!assets.Any())
            return;

        bool maskActive = false;
        try
        {
            device.BeginSelectionMask();
            maskActive = true;

            device.SetFillModeSolid();
            device.SetCullModeDefault();
            device.ApplyRasterState();
            device.SetDefaultDepthState();
            device.SetBlendStateAlphaBlend();
            device.UpdateAllStates();

            isDrawingSelectionMask = true;
            foreach (IRenderableAsset a in assets)
                a.Draw(this);
            isDrawingSelectionMask = false;
            device.EndSelectionMask();
            maskActive = false;

            device.SetCullModeNone();
            device.SetFillModeDefault();
            device.ApplyRasterState();
            device.SetDepthStateNone();
            device.SetBlendStateAlphaBlend();
            device.UpdateAllStates();

            outlineBuffer.Update(new OutlineRenderData()
            {
                Color = new Vector4(selectedColor.X, selectedColor.Y, selectedColor.Z, 1f),
                Settings = new Vector4(selectionOutlineThickness, 0, 0, 0)
            });

            device.UseShader("Outline", ShaderSources.Outline, SdlVertexLayout.None, outlineBuffer);
            device.Draw(null, null, 3, 0, SDL.GPUPrimitiveType.TriangleList, device.SelectionMask);
        }
        finally
        {
            isDrawingSelectionMask = false;
            if (maskActive)
                device.EndSelectionMask();
            device.SetCullModeNone();
            device.SetFillModeDefault();
            device.ApplyRasterState();
            device.SetDefaultDepthState();
            device.SetBlendStateAlphaBlend();
            device.UpdateAllStates();
        }
    }

    public RenderTexture whiteDefault;
    public RenderTexture arrowDefault;

    public void LoadTexture()
    {
        if (whiteDefault == null || (whiteDefault != null && whiteDefault.IsDisposed))
            whiteDefault = TextureRenderer.CreateWhiteDefault(device);
        if (arrowDefault == null || (arrowDefault != null && arrowDefault.IsDisposed))
            arrowDefault = TextureRenderer.CreateArrowDefault(device);
    }

    public SharpMesh Cone { get; private set; }
    public SharpMesh Cube { get; private set; }
    private SharpMesh CubeWireframe;
    public SharpMesh Cylinder { get; private set; }
    private SharpMesh CylinderWireframe;
    public SharpMesh Plane { get; private set; }
    public SharpMesh Pyramid { get; private set; }
    public SharpMesh Sphere { get; private set; }
    private SharpMesh SphereWireframe;
    public SharpMesh Torus { get; private set; }

    private bool drawingWidgetWireframe;
#if DEBUG
    public SharpMesh BoundingBox { get; private set; }
    public List<Vector3> boundingBoxVertices;
#endif

    public List<Vector3> coneVertices;
    public List<RenderWareFile.Triangle> coneTriangles;
    public List<Vector3> cubeVertices;
    public List<RenderWareFile.Triangle> cubeTriangles;
    public List<Vector3> cylinderVertices;
    public List<RenderWareFile.Triangle> cylinderTriangles;
    public List<Vector3> planeVertices;
    public List<RenderWareFile.Triangle> planeTriangles;
    public List<Vector3> pyramidVertices;
    public List<RenderWareFile.Triangle> pyramidTriangles;
    public List<Vector3> sphereVertices;
    public List<RenderWareFile.Triangle> sphereTriangles;
    public List<Vector3> torusVertices;
    public List<RenderWareFile.Triangle> torusTriangles;

    public void LoadModels()
    {
        if (disposed)
            throw new ObjectDisposedException(nameof(SharpRenderer));

        DisposeModels();
        try
        {
            (Cube, CubeWireframe) = CreateShapeMesh(WidgetShapes.Box(), true, true, out cubeVertices, out cubeTriangles);
            (Cylinder, CylinderWireframe) = CreateShapeMesh(WidgetShapes.Cylinder(), true, true, out cylinderVertices, out cylinderTriangles);
            (Pyramid, _) = CreateShapeMesh(WidgetShapes.Pyramid(), true, false, out pyramidVertices, out pyramidTriangles);
            (Sphere, _) = CreateShapeMesh(WidgetShapes.Sphere(0.5f, 32, 16), true, false, out sphereVertices, out sphereTriangles);
            (_, SphereWireframe) = CreateShapeMesh(WidgetShapes.Sphere(0.5f, 12, 6), false, true, out _, out _);
            (Torus, _) = CreateShapeMesh(WidgetShapes.Torus(), true, false, out torusVertices, out torusTriangles);
            (Cone, _) = CreateShapeMesh(WidgetShapes.Cone(), true, false, out coneVertices, out coneTriangles);

            CreatePlaneMesh();
#if DEBUG
            CreateBoundingBoxMesh();
#endif
            GizmoBase.VertexBuffer = device.CreateVertexBuffer([Vector3.Zero, Vector3.ForwardLH]);
            AssetCAM.CamVertexBuffer = device.CreateVertexBuffer([Vector3.Zero, Vector3.Up * 0.8f]);
        }
        catch
        {
            DisposeModels();
            throw;
        }
    }

    private (SharpMesh solid, SharpMesh wireframe) CreateShapeMesh(ShapeGeometry shape, bool createSolid, bool createWireframe,
        out List<Vector3> vertices, out List<RenderWareFile.Triangle> triangles)
    {
        vertices = shape.Vertices;
        triangles = shape.Triangles;
        var vertexData = vertices.Select(v => new Vertex(v)).ToArray();
        var wireframe = createWireframe && shape.WireframeIndices.Count != 0 ? SharpMesh.Create(device, vertexData,
            shape.WireframeIndices.ToArray(), SDL.GPUPrimitiveType.LineList) : null;
        try
        {
            if (!createSolid)
                return (null, wireframe);
            var indices = triangles.SelectMany(t => new[] { (int)t.vertex1, t.vertex2, t.vertex3 }).ToArray();
            return (SharpMesh.Create(device, vertexData, indices), wireframe);
        }
        catch
        {
            wireframe?.Dispose();
            wireframe = null;
            throw;
        }
    }

    public void CreatePlaneMesh()
    {
        planeVertices = [];
        planeTriangles = [];

        List<VertexColoredTextured> vertexList = new List<VertexColoredTextured>
        {
            new VertexColoredTextured(new Vector3(0f, 0f, 0), new Vector2(0, -1), new Color(255, 255, 255, 255)),
            new VertexColoredTextured(new Vector3(0f, -1, 0), new Vector2(0, 0), new Color(255, 255, 255, 255)),
            new VertexColoredTextured(new Vector3(1f, 0f, 0), new Vector2(1, -1), new Color(255, 255, 255, 255)),
            new VertexColoredTextured(new Vector3(1f, -1f, 0), new Vector2(1, 0), new Color(255, 255, 255, 255))
        };

        foreach (VertexColoredTextured v in vertexList)
            planeVertices.Add((Vector3)v.Position);

        List<int> indexList = new List<int>
        {
            0, 1, 2, 3, 2, 1
        };

        planeTriangles.Add(new RenderWareFile.Triangle(0, 0, 1, 2));
        planeTriangles.Add(new RenderWareFile.Triangle(0, 3, 2, 1));

        var plane = SharpMesh.Create(device, vertexList.ToArray(), indexList.ToArray());
        Plane?.Dispose();
        Plane = plane;
    }

#if DEBUG
    private void CreateBoundingBoxMesh()
    {
        boundingBoxVertices = new()
        {
            new Vector3(-0.5f, 0.5f, -0.5f),
            new Vector3(-0.5f, 0.5f, 0.5f),
            new Vector3(0.5f, 0.5f, 0.5f),
            new Vector3(0.5f, 0.5f, -0.5f),
            new Vector3(-0.5f, -0.5f, -0.5f),
            new Vector3(-0.5f, -0.5f, 0.5f),
            new Vector3(0.5f, -0.5f, 0.5f),
            new Vector3(0.5f, -0.5f, -0.5f),
        };

        List<int> bboxLines = new()
        {
           0, 1, 1, 2, 2, 3, 3, 0, 0, 4, 4, 5, 5, 6, 6, 7, 7, 4, 1, 5, 2, 6, 3, 7
        };

        BoundingBox = SharpMesh.Create(device, boundingBoxVertices.Select(v => new Vertex(v)).ToArray(), bboxLines.ToArray(), SDL.GPUPrimitiveType.LineList);
    }
#endif

    public void SetSelectionColor(System.Drawing.Color color)
    {
        colors.selectedColor = new Vector4(color.R / 255f, color.G / 255f, color.B / 255f, selectedColor.W);
        colors.selectedObjectColor = new Vector4(color.R / 255f, color.G / 255f, color.B / 255f, selectedObjectColor.W);
    }

    public void SetWidgetColor(System.Drawing.Color color)
    {
        SetWidgetColor(new Vector4(color.R / 255f, color.G / 255f, color.B / 255f, normalColor.W));
    }

    public void SetWidgetColor(Vector4 widgetColor)
    {
        widgetColor.W = normalColor.W;
        colors.normalColor = widgetColor;
    }

    public void SetTrigColor(System.Drawing.Color color)
    {
        SetTrigColor(new Vector4(color.R / 255f, color.G / 255f, color.B / 255f, trigColor.W));
    }

    public void SetTrigColor(Vector4 widgetColor)
    {
        widgetColor.W = trigColor.W;
        colors.trigColor = widgetColor;
    }

    public void SetMvptColor(System.Drawing.Color color)
    {
        SetMvptColor(new Vector4(color.R / 255f, color.G / 255f, color.B / 255f, mvptColor.W));
    }

    public void SetMvptColor(Vector4 widgetColor)
    {
        widgetColor.W = mvptColor.W;
        colors.mvptColor = widgetColor;
    }

    public void SetSfxColor(System.Drawing.Color color)
    {
        SetSfxColor(new Vector4(color.R / 255f, color.G / 255f, color.B / 255f, sfxColor.W));
    }

    public void SetSfxColor(Vector4 widgetColor)
    {
        widgetColor.W = sfxColor.W;
        colors.sfxColor = widgetColor;
    }

    public void ResetColors()
    {
        backgroundColor = defaultBackgroundColor;
        colors = RendererColors.Default;
    }

    public RendererColors colors;
    public Vector4 normalColor => colors.normalColor;
    public Vector4 trigColor => colors.trigColor;
    public Vector4 mvptColor => colors.mvptColor;
    public Vector4 sfxColor => colors.sfxColor;
    public Vector4 selectedColor => colors.selectedColor;
    public Vector4 selectedObjectColor => colors.selectedObjectColor;

    DefaultRenderData renderData;

#if DEBUG
    public void DrawBoundingBox(BoundingBox bbox)
    {
        float height = bbox.Maximum.Y - bbox.Minimum.Y;
        float width = bbox.Maximum.X - bbox.Minimum.X;
        float depth = bbox.Maximum.Z - bbox.Minimum.Z;

        renderData.worldViewProjection = Matrix.Scaling(width, height, depth) * Matrix.Translation(bbox.Center) * viewProjection;
        renderData.Color = new Vector4(1f, 0f, 0f, 1f);

        device.SetCullModeNone();
        device.ApplyRasterState();
        device.SetBlendStateAlphaBlend();
        device.SetDefaultDepthState();
        device.UpdateAllStates();

        UseBasicShader(renderData);

        BoundingBox.Draw(device);
    }
#endif

    public void DrawCube(Matrix world, bool isSelected, float multiplier = 0.5f, Vector4? color = null)
    {
        renderData.worldViewProjection = Matrix.Scaling(multiplier) * world * viewProjection;
        renderData.Color = color ?? (isSelected ? selectedColor : normalColor);
        renderData.Color.W = WidgetAlpha - (isSelected ? 0.1f : 0);

        device.SetCullModeNone();
        device.ApplyRasterState();
        device.SetBlendStateAlphaBlend();
        device.DisableDepthBufferWrite();
        device.UpdateAllStates();

        UseBasicShader(renderData);

        (drawingWidgetWireframe ? CubeWireframe : Cube).Draw(device);
    }

    public void DrawPyramid(Matrix world, bool isSelected, float multiplier = 0.5f, Vector4? color = null)
    {
        renderData.worldViewProjection = Matrix.Scaling(multiplier) * world * viewProjection;
        renderData.Color = isSelected ? selectedColor : (color ?? normalColor);
        renderData.Color.W = WidgetAlpha - (isSelected ? 0.1f : 0);

        device.SetCullModeNone();
        device.ApplyRasterState();
        device.SetBlendStateAlphaBlend();
        device.DisableDepthBufferWrite();
        device.UpdateAllStates();

        UseBasicShader(renderData);

        Pyramid.Draw(device);
    }

    public void DrawSphere(Matrix world, bool isSelected, Vector4 normalColor)
    {
        renderData.worldViewProjection = world * viewProjection;
        renderData.Color = isSelected ? selectedColor : normalColor;
        renderData.Color.W = WidgetAlpha - (isSelected ? 0.1f : 0);

        device.SetCullModeNone();
        device.ApplyRasterState();
        device.SetBlendStateAlphaBlend();
        device.DisableDepthBufferWrite();
        device.UpdateAllStates();

        UseBasicShader(renderData);

        (drawingWidgetWireframe ? SphereWireframe : Sphere).Draw(device);
    }

    public void DrawSphere(BoundingSphere sphere, bool isSelected, Vector4 normalColor)
    {
        var world = Matrix.Scaling(sphere.Radius * 2f) * Matrix.Translation(sphere.Center);
        renderData.worldViewProjection = world * viewProjection;
        renderData.Color = isSelected ? selectedColor : normalColor;
        renderData.Color.W = WidgetAlpha - (isSelected ? 0.1f : 0);

        device.SetCullModeNone();
        device.ApplyRasterState();
        device.SetBlendStateAlphaBlend();
        device.DisableDepthBufferWrite();
        device.UpdateAllStates();

        UseBasicShader(renderData);

        (drawingWidgetWireframe ? SphereWireframe : Sphere).Draw(device);
    }

    public void DrawCylinder(Matrix world, bool isSelected, Vector4 normalColor)
    {
        renderData.worldViewProjection = world * viewProjection;
        renderData.Color = isSelected ? selectedColor : normalColor;
        renderData.Color.W = WidgetAlpha - (isSelected ? 0.1f : 0);

        device.SetCullModeNone();
        device.ApplyRasterState();
        device.SetBlendStateAlphaBlend();
        device.DisableDepthBufferWrite();
        device.UpdateAllStates();

        UseBasicShader(renderData);

        (drawingWidgetWireframe ? CylinderWireframe : Cylinder).Draw(device);
    }

    public void DrawPlane(Matrix world, bool isSelected, uint textureAssetID, Vector3 uvAnimOffset)
    {
        UvAnimRenderData renderData;
        renderData.worldViewProjection = world * viewProjection;
        renderData.Color = isSelected ? selectedColor : Vector4.One;
        renderData.UvAnimOffset = (Vector4)uvAnimOffset;

        UseTintedShader(renderData);

        device.SetTexture(Program.TextureManager.GetTextureFromDictionary(textureAssetID));

        Plane.Draw(device);
    }

    public void DrawPlaneText(Matrix world, bool isSelected, Vector3 uvAnimOffset, RenderTexture texture = null)
    {
        UvAnimRenderData renderData;
        renderData.worldViewProjection = world * viewProjection;
        renderData.Color = isSelected ? selectedColor : Vector4.One;
        renderData.UvAnimOffset = (Vector4)uvAnimOffset;

        UseTintedShader(renderData);

        texture ??= whiteDefault;

        device.SetTexture(texture);

        Plane.Draw(device);
    }

    public List<RenderVertexBuffer> completeVertexBufferList = new List<RenderVertexBuffer>();

    public void DrawSpline(RenderVertexBuffer VertexBuffer, int vertexCount, Matrix world, Vector4 color, bool lineList)
    {
        renderData.worldViewProjection = world * viewProjection;
        renderData.Color = color;

        UseBasicShader(renderData);

        device.Draw(VertexBuffer.Handle, null, vertexCount, 0,
            lineList ? SDL.GPUPrimitiveType.LineList : SDL.GPUPrimitiveType.LineStrip);
    }

    private bool playingFly = false;
    private bool recordingFly = false;
    private InternalFlyEditor flyToPlay;

    public void PlayFly(InternalFlyEditor internalFlyEditor)
    {
        playingFly = true;
        flyToPlay = internalFlyEditor;
    }

    public void RecordFly(InternalFlyEditor internalFlyEditor)
    {
        recordingFly = true;
        flyToPlay = internalFlyEditor;
    }

    public void StopFly()
    {
        playingFly = false;
        recordingFly = false;
        flyToPlay = null;
    }

    public Matrix viewProjection;
    public Color4 backgroundColor;
    public static Color4 defaultBackgroundColor => new Color4(0.05f, 0.05f, 0.15f, 1f);

    public BoundingFrustum frustum;

    public bool isDrawingUI = false;
    public const float DefaultLODTDistance = 10000f;
    public bool RenderVertexColors = true;
    public bool WireframeWidgets = false;
    public float WidgetAlpha;

    private float GetTransparentRenderDepth(IRenderableAsset asset)
    {
        if (asset is EntityAsset entity)
            return entity.GetCameraDepth(Camera.Position, Camera.Forward);

        BoundingBox bounds = asset switch
        {
            AssetVOLU volume => volume.GetBoundingBox(),
            AssetSFX sfx => sfx.GetBoundingBox(),
            AssetSDFX sdfx => sdfx.GetBoundingBox(),
            AssetMVPT mvpt => mvpt.GetBoundingBox(),
            RenderableDynaBase dyna => dyna.GetBoundingBox(),
            _ => default,
        };

        if (bounds.Minimum != bounds.Maximum)
            return Vector3.Dot(bounds.Center - Camera.Position, Camera.Forward);

        return asset.GetDistanceFrom(Camera.Position);
    }

    private AssetFOG _fog;
    public AssetFOG Fog
    {
        get => _fog;
        set
        {
            _fog = value;
            if (value != null)
                backgroundColor = new Color4(value.BackgroundColor.ToVector4());
            else
                backgroundColor = defaultBackgroundColor;
        }
    }

    private Stopwatch stopwatch = new Stopwatch();
    private const float TARGET_FRAME_TIME = 1.0f / 60.0f;
    private const float MAX_MOVEMENT_PREVIEW_STEP = 0.25f;
#if DEBUG
    public static int TotalDrawCalls = 0;
    public static int TotalVerticesDrawn = 0;
    public static int TotalObjectsDrawn = 0;
    public static int TotalAtomicsDrawn = 0;
    public List<string> debugSelectedObjects = new();
    private SharpMesh debugTextMesh;
    private RenderTexture debugTextTexture;
    private (int Width, int Height, int ViewWidth, int ViewHeight) debugTextSize;

    private void DrawDebugText(float elapsedSeconds)
    {
if (true)
return;

        int width = device.Control.ClientSize.Width;
        int height = device.Control.ClientSize.Height;
        if (width <= 0 || height <= 0)
            return;

        int textWidth = Math.Min(width, debugSelectedObjects.Count == 0 ? 400 : width);
        int textHeight = Math.Min(height, Math.Max(110, debugSelectedObjects.Count * 15 + 24));
        using var bitmap = new System.Drawing.Bitmap(textWidth, textHeight);
        using (var graphics = System.Drawing.Graphics.FromImage(bitmap))
        using (var font = new System.Drawing.Font("Arial", 18f, System.Drawing.GraphicsUnit.Pixel))
        {
            graphics.Clear(System.Drawing.Color.Transparent);
            graphics.DrawString($"Draw Calls: {TotalDrawCalls}", font, System.Drawing.Brushes.Red, 0, 0);
            graphics.DrawString($"Vertices: {TotalVerticesDrawn}", font, System.Drawing.Brushes.Red, 0, 20);
            graphics.DrawString($"Frame Time (ms): {elapsedSeconds * 1000}", font, System.Drawing.Brushes.Red, 0, 40);
            graphics.DrawString($"Objects: {TotalObjectsDrawn}", font, System.Drawing.Brushes.Red, 0, 60);
            graphics.DrawString($"Atomics: {TotalAtomicsDrawn}", font, System.Drawing.Brushes.Red, 0, 80);
            for (int i = 0; i < debugSelectedObjects.Count; i++)
                graphics.DrawString(debugSelectedObjects[i], font, System.Drawing.Brushes.Red, 1000, i * 15);
        }

        debugTextTexture = TextureRenderer.CreateTextureFromBitmap(device, bitmap, generateMipmaps: false);
        var size = (textWidth, textHeight, width, height);
        if (debugTextMesh == null || debugTextSize != size)
        {
            float right = -1f + 2f * textWidth / width;
            float bottom = 1f - 2f * textHeight / height;
            var mesh = SharpMesh.Create(device, new[]
            {
                new VertexColoredTextured(new Vector3(-1, 1, 0), new Vector2(0, 0), Color.White),
                new VertexColoredTextured(new Vector3(-1, bottom, 0), new Vector2(0, 1), Color.White),
                new VertexColoredTextured(new Vector3(right, 1, 0), new Vector2(1, 0), Color.White),
                new VertexColoredTextured(new Vector3(right, bottom, 0), new Vector2(1, 1), Color.White)
            }, new[] { 0, 1, 2, 3, 2, 1 });
            debugTextMesh?.Dispose();
            debugTextMesh = mesh;
            debugTextSize = size;
        }
        var oldSampler = device.SamplerSettings;
        var oldState = device.CaptureState();
        try
        {
            device.SetSampler(new SdlSamplerSettings(SDL3.SDL.GPUSamplerAddressMode.ClampToEdge,
                SDL3.SDL.GPUSamplerAddressMode.ClampToEdge));
            device.SetCullModeNone();
            device.SetFillModeSolid();
            device.ApplyRasterState();
            device.SetDepthStateNone();
            device.SetBlendStateAlphaBlend();
            device.UpdateAllStates();
            UseTintedShader(new UvAnimRenderData { worldViewProjection = Matrix.Identity, Color = Vector4.One });
            device.SetTexture(debugTextTexture);
            debugTextMesh.Draw(device);
        }
        finally
        {
            device.SetSampler(oldSampler);
            device.RestoreState(oldState);
        }
    }
#endif

    public float TransformScaleFactor { get; private set; } = 1.0f;

    private void MainLoop(System.Drawing.Size controlSize)
    {
        if (!stopwatch.IsRunning)
        {
            stopwatch.Start(); // Start the stopwatch for the first frame
        }

        //Resizing
        if (device.MustResize)
        {
            device.Resize();
            if (controlSize.Width > 0 && controlSize.Height > 0)
                Camera.AspectRatio = (float)controlSize.Width / controlSize.Height;
        }

        // Calculate the time elapsed since the last frame
        float elapsedSeconds = Convert.ToSingle(stopwatch.Elapsed.TotalSeconds);
        stopwatch.Restart(); // Restart the stopwatch for the next frame

        // Calculate the scaling factor
        TransformScaleFactor = elapsedSeconds / TARGET_FRAME_TIME;

        // Movement preview advances by real time, measured in 60 fps frames. Long pauses (e.g. a dialog box) are capped so objects don't jump ahead.
        double movementPreviewFrames = Math.Min(elapsedSeconds, MAX_MOVEMENT_PREVIEW_STEP) / TARGET_FRAME_TIME;

        Program.MainForm.KeyboardController();
        Camera.Update();

        sharpFPS.Update();

        if (!device.BeginFrame(backgroundColor))
            return;
        try
        {
#if DEBUG
        TotalDrawCalls = 0;
        TotalVerticesDrawn = 0;
        TotalObjectsDrawn = 0;
        TotalAtomicsDrawn = 0;
        debugSelectedObjects.Clear();
#endif

        if (!AssetFOG.DontRender && Fog != null)
            Camera.FarPlane = (float)Fog.EndDistance;

        if (isDrawingUI)
        {
            viewProjection = Matrix.OrthoOffCenterRH(0, 640, -480, 0, -Camera.FarPlane, Camera.FarPlane);

            var draw = Assets.GetRenderableAssets().OfType<AssetUI>().Where(a => a.ShouldDraw(this)).OrderByDescending(f => f.PositionZ);
            foreach (IRenderableAsset a in draw)
                a.Draw(this);
        }
        else
        {
            if (recordingFly)
                flyToPlay.Record();
            else if (playingFly)
                flyToPlay.Play();

            Program.MainForm.SetToolStripStatusLabel($"{Camera} | FPS: {sharpFPS.FPS}");

            Matrix view = Camera.ViewMatrix;
            viewProjection = view * Camera.ProjectionMatrix;
            frustum = new BoundingFrustum(view * Camera.BiggerFovProjectionMatrix);

            device.SetFillModeDefault();
            WidgetAlpha = 0.5f;

            foreach (var a in Assets.GetRenderableJSPs())
                if (a.ShouldDraw(this))
                    a.Draw(this);

            HashSet<IRenderableAsset> renderableAssets = new HashSet<IRenderableAsset>();

            foreach (IRenderableAsset a in Assets.GetRenderableAssets())
            {
                if (a.ShouldDraw(this))
                    renderableAssets.Add(a);
                if (EntityAsset.movementPreview && a is EntityAsset entity)
                    entity.UpdateMovementPreview(movementPreviewFrames);
            }

            var renderableAssetsTrans = new HashSet<IRenderableAsset>();
            var renderableWidgets = new HashSet<IRenderableAsset>();

            foreach (IRenderableAsset a in renderableAssets)
                if (a is AssetTRIG or AssetVOLU or AssetSFX or AssetSDFX or DynaEffectLight or DynaEffectScreenWarp or AssetMVPT { DrawAsPoint: false })
                    renderableWidgets.Add(a);
                else if (a.SpecialBlendMode(this))
                    renderableAssetsTrans.Add(a);
                else
                    a.Draw(this);

            foreach (IRenderableAsset a in renderableAssetsTrans
                .OrderByDescending(GetTransparentRenderDepth)
                .ThenBy(a => a.assetID))
                a.Draw(this);

            if (WireframeWidgets)
            {
                foreach (IRenderableAsset a in renderableWidgets
                    .OrderByDescending(GetTransparentRenderDepth)
                    .ThenBy(a => a.assetID))
                {
                    if (((Asset)a).isSelected)
                    {
                        WidgetAlpha = 0.4f;
                        device.SetFillModeSolid();
                        a.Draw(this);
                    }
                    WidgetAlpha = 0.9f;
                    device.SetFillModeWireframe();
                    drawingWidgetWireframe = true;
                    try
                    {
                        a.Draw(this);
                    }
                    finally
                    {
                        drawingWidgetWireframe = false;
                    }
                }
            }
            else
            {
                WidgetAlpha = 0.3f;
                foreach (IRenderableAsset a in renderableWidgets
                    .OrderByDescending(GetTransparentRenderDepth)
                    .ThenBy(a => a.assetID))
                    a.Draw(this);
            }

            if (showSelectionOutline)
                DrawSelectionOutline([.. Assets.GetSelectedJSPs(), .. renderableAssets.Where(a => ((Asset)a).isSelected)]);
        }
#if DEBUG
        DrawDebugText(elapsedSeconds);
#endif
        device.SetCullModeNone();
        device.ApplyRasterState();
        device.SetBlendStateAlphaBlend();
        device.UpdateAllStates();

        Program.MainForm.gizmoManager.RenderGizmos(this);
        Program.MainForm.markerConnector.Draw(this);

        }
        finally
        {
            device.Present();
#if DEBUG
            debugTextTexture?.Dispose();
            debugTextTexture = null;
#endif
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NativeMessage
    {
        public IntPtr Window;
        public uint Message;
        public UIntPtr WParam;
        public IntPtr LParam;
        public uint Time;
        public int X;
        public int Y;
        public uint Private;
    }

    [DllImport("user32.dll", EntryPoint = "PeekMessageW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool PeekMessage(out NativeMessage message, IntPtr window, uint minimum, uint maximum, uint flags);

    public void RunMainLoop(Control control)
    {
        Application.Idle += OnApplicationIdle;
        control.Disposed += OnRenderControlDisposed;
    }

    private void OnApplicationIdle(object sender, EventArgs e)
    {
        while (!disposed && !device.Control.IsDisposed && !PeekMessage(out _, IntPtr.Zero, 0, 0, 0))
        {
            if (!device.Control.Visible || device.Control.ClientSize.Width <= 0 ||
                device.Control.ClientSize.Height <= 0 || device.Control.FindForm()?.WindowState == FormWindowState.Minimized)
                return;
            MainLoop(device.Control.Size);
        }
    }

    private void OnRenderControlDisposed(object sender, EventArgs e)
    {
        Dispose();
    }

    private void DisposeModels()
    {
        Utilities.Dispose(ref GizmoBase.VertexBuffer);
        Utilities.Dispose(ref AssetCAM.CamVertexBuffer);

        Cube?.Dispose();
        Cube = null;
        Cylinder?.Dispose();
        Cylinder = null;
        Pyramid?.Dispose();
        Pyramid = null;
        Sphere?.Dispose();
        Sphere = null;
        Plane?.Dispose();
        Plane = null;
        Torus?.Dispose();
        Torus = null;
        Cone?.Dispose();
        Cone = null;
        Utilities.Dispose(ref CubeWireframe);
        Utilities.Dispose(ref CylinderWireframe);
        Utilities.Dispose(ref SphereWireframe);
#if DEBUG
        BoundingBox?.Dispose();
        BoundingBox = null;
        debugTextMesh?.Dispose();
        debugTextMesh = null;
        debugTextTexture?.Dispose();
        debugTextTexture = null;
#endif
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        Application.Idle -= OnApplicationIdle;
        if (device != null)
            device.Control.Disposed -= OnRenderControlDisposed;

        SoundUtility_vgmstream.Dispose();
        Program.TextureManager?.DisposeTextures();
        Utilities.Dispose(ref arrowDefault);
        Utilities.Dispose(ref whiteDefault);
        DisposeModels();

        basicBuffer.Dispose();
        tintedBuffer.Dispose();
        fogLightBuffer.Dispose();
        jspBuffer.Dispose();
        outlineBuffer.Dispose();

        foreach (SharpMesh mesh in RenderWareModelFile.completeMeshList)
            mesh?.Dispose();
        RenderWareModelFile.completeMeshList.Clear();

        foreach (var buffer in completeVertexBufferList)
            buffer?.Dispose();
        completeVertexBufferList.Clear();

        device?.Dispose();
    }
}
