using IndustrialPark.ArchiveEditors;
using IndustrialPark.Assets;
using IndustrialPark.Gizmos;
using IndustrialPark.RenderData;
using IndustrialPark.SoundUtility;
using HipHopFile;
using SharpDX;
using SharpDX.Direct3D11;
using SharpDX.DXGI;
using SharpDX.Windows;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace IndustrialPark;

public class SharpRenderer : IDisposable
{
    public static IOrderedEnumerable<(AssetJSP Asset, int AtomicIndex, xJSPNodeInfo[] NodeInfos)> OrderJspNodes(
        IEnumerable<(AssetJSP Asset, int AtomicIndex, xJSPNodeInfo[] NodeInfos)> nodes) =>
        nodes.OrderBy(n => n.NodeInfos[n.AtomicIndex].sortOrder)
            .ThenBy(n => n.NodeInfos[n.AtomicIndex].DisableZBufferWrite);

    private bool disposed;

    public SharpDevice device;
    public SharpCamera Camera = new SharpCamera();
    public SharpFPS sharpFPS;

    public AssetRenderer Assets = new AssetRenderer();

    public SharpRenderer(Control control)
    {
#if !DEBUG
        try
        {
#endif
            device = new SharpDevice(control, false);
#if !DEBUG
    }
        catch (Exception e)
        {
            MessageBox.Show("Error setting up DirectX11 renderer: " + e.Message);
            return;
        }
#endif

        LoadModels();

        sharpFPS = new SharpFPS();
        Camera.AspectRatio = (float)control.ClientSize.Width / control.ClientSize.Height;
        Camera.Reset();
        ResetColors();
        SetSharpShader();
        LoadTexture();
    }

    public SharpShader basicShader;
    public ConstantBuffer<DefaultRenderData> basicBuffer;

    public SharpShader defaultShader;
    public ConstantBuffer<Matrix> defaultBuffer;

    public SharpShader tintedShader;
    public ConstantBuffer<UvAnimRenderData> tintedBuffer;

    public SharpShader fogLightShader;
    public SharpShader fogLightDualShader;
    public ConstantBuffer<FogLightRenderData> fogLightBuffer;

    public VertexShader outlineVertexShader;
    public PixelShader outlinePixelShader;
    public ConstantBuffer<OutlineRenderData> outlineBuffer;

    public bool showSelectionOutline = true;
    /// <summary>
    /// True while selected assets are being drawn into the selection mask, so they can skip drawing extras (e.g. debug bounding boxes) that shouldn't be outlined
    /// </summary>
    public bool isDrawingSelectionMask { get; private set; }
    public int selectionOutlineThickness = 2;

    public SharpShader jspShader;
    public SharpShader jspDualShader;
    public ConstantBuffer<JspRenderData> jspBuffer;

    public void SetSharpShader()
    {
        basicShader = new SharpShader(device, Path.Combine(Program.ResourcesFolder, "SharpDX", "Shader_Basic.hlsl"),
            new SharpShaderDescription() { VertexShaderFunction = "VS", PixelShaderFunction = "PS" },
            new InputElement[] {
                    new InputElement("POSITION", 0, Format.R32G32B32_Float, 0, 0)
            });

        basicBuffer = new ConstantBuffer<DefaultRenderData>(device.Device);

        defaultShader = new SharpShader(device, Path.Combine(Program.ResourcesFolder, "SharpDX", "Shader_Default.hlsl"),
            new SharpShaderDescription() { VertexShaderFunction = "VS", PixelShaderFunction = "PS" },
            new InputElement[] {
                    new InputElement("POSITION", 0, Format.R32G32B32_Float, 0, 0),
                    new InputElement("COLOR", 0, Format.R8G8B8A8_UNorm, 12, 0),
                    new InputElement("TEXCOORD", 0, Format.R32G32_Float, 16, 0)
            });

        defaultBuffer = new ConstantBuffer<Matrix>(device.Device);

        tintedShader = new SharpShader(device, Path.Combine(Program.ResourcesFolder, "SharpDX", "Shader_Tinted.hlsl"),
            new SharpShaderDescription() { VertexShaderFunction = "VS", PixelShaderFunction = "PS" },
            new InputElement[] {
                    new InputElement("POSITION", 0, Format.R32G32B32A32_Float, 0, 0),
                    new InputElement("COLOR", 0, Format.R8G8B8A8_UNorm, 16, 0),
                    new InputElement("TEXCOORD", 0, Format.R32G32_Float, 20, 0)
            });

        tintedBuffer = new ConstantBuffer<UvAnimRenderData>(device.Device);

        fogLightShader = new SharpShader(device, Path.Combine(Program.ResourcesFolder, "SharpDX", "Shader_FogLight.hlsl"),
            new SharpShaderDescription() { VertexShaderFunction = "VS", PixelShaderFunction = "PS" },
            new InputElement[] {
                    new InputElement("POSITION", 0, Format.R32G32B32A32_Float, 0, 0),
                    new InputElement("COLOR", 0, Format.R8G8B8A8_UNorm, 16, 0),
                    new InputElement("TEXCOORD", 0, Format.R32G32_Float, 20, 0),
                    new InputElement("NORMAL", 0, Format.R32G32B32_Float, 28, 0)
            });
        fogLightBuffer = new ConstantBuffer<FogLightRenderData>(device.Device);

        fogLightDualShader = new SharpShader(device, Path.Combine(Program.ResourcesFolder, "SharpDX", "Shader_FogLight.hlsl"),
            new SharpShaderDescription() { VertexShaderFunction = "VS_Dual", PixelShaderFunction = "PS_Dual" },
            new InputElement[] {
                    new InputElement("POSITION", 0, Format.R32G32B32A32_Float, 0, 0),
                    new InputElement("COLOR", 0, Format.R8G8B8A8_UNorm, 16, 0),
                    new InputElement("TEXCOORD", 0, Format.R32G32_Float, 20, 0),
                    new InputElement("NORMAL", 0, Format.R32G32B32_Float, 28, 0),
                    new InputElement("TEXCOORD", 1, Format.R32G32_Float, 40, 0)
            });

        jspShader = new SharpShader(device, Path.Combine(Program.ResourcesFolder, "SharpDX", "Shader_JSP.hlsl"),
            new SharpShaderDescription() { VertexShaderFunction = "VS", PixelShaderFunction = "PS" },
            new InputElement[] {
                    new InputElement("POSITION", 0, Format.R32G32B32A32_Float, 0, 0),
                    new InputElement("COLOR", 0, Format.R8G8B8A8_UNorm, 16, 0),
                    new InputElement("TEXCOORD", 0, Format.R32G32_Float, 20, 0),
                    new InputElement("TEXCOORD", 1, Format.R32G32_Float, 40, 0),
            });
        jspBuffer = new ConstantBuffer<JspRenderData>(device.Device);

        jspDualShader = new SharpShader(device, Path.Combine(Program.ResourcesFolder, "SharpDX", "Shader_JSP.hlsl"),
            new SharpShaderDescription() { VertexShaderFunction = "VS", PixelShaderFunction = "PS_Dual" },
            new InputElement[] {
                    new InputElement("POSITION", 0, Format.R32G32B32A32_Float, 0, 0),
                    new InputElement("COLOR", 0, Format.R8G8B8A8_UNorm, 16, 0),
                    new InputElement("TEXCOORD", 0, Format.R32G32_Float, 20, 0),
                    new InputElement("TEXCOORD", 1, Format.R32G32_Float, 40, 0),
            });

        // The outline is a fullscreen pass with no vertex input, so it doesn't use SharpShader (which needs an input layout)
        string outlinePath = Path.Combine(Program.ResourcesFolder, "SharpDX", "Shader_Outline.hlsl");
        using (var vsByteCode = SharpDX.D3DCompiler.ShaderBytecode.CompileFromFile(outlinePath, "VS", "vs_5_0"))
            outlineVertexShader = new VertexShader(device.Device, vsByteCode);
        using (var psByteCode = SharpDX.D3DCompiler.ShaderBytecode.CompileFromFile(outlinePath, "PS", "ps_5_0"))
            outlinePixelShader = new PixelShader(device.Device, psByteCode);
        outlineBuffer = new ConstantBuffer<OutlineRenderData>(device.Device);
    }

    /// <summary>
    /// Draws the selected assets into an offscreen mask, then draws an outline around the mask onto the back buffer.
    /// </summary>
    private void DrawSelectionOutline(IEnumerable<IRenderableAsset> assets)
    {
        if (!assets.Any())
            return;

        var context = device.DeviceContext;
        try
        {
            device.SetSelectionMaskTarget();
            device.SelectionMaskMode = true;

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
            device.SelectionMaskMode = false;

            device.SetDefaultTargers();

            device.SetCullModeNone();
            device.SetFillModeDefault();
            device.ApplyRasterState();
            device.SetDepthStateNone();
            device.SetBlendStateAlphaBlend();
            device.UpdateAllStates();

            outlineBuffer.UpdateValue(new OutlineRenderData()
            {
                Color = new Vector4(selectedColor.X, selectedColor.Y, selectedColor.Z, 1f),
                Settings = new Vector4(selectionOutlineThickness, 0, 0, 0)
            });

            context.InputAssembler.InputLayout = null;
            context.InputAssembler.PrimitiveTopology = SharpDX.Direct3D.PrimitiveTopology.TriangleList;
            context.VertexShader.Set(outlineVertexShader);
            context.PixelShader.Set(outlinePixelShader);
            context.GeometryShader.Set(null);
            context.DomainShader.Set(null);
            context.HullShader.Set(null);
            context.PixelShader.SetConstantBuffer(0, outlineBuffer.Buffer);
            context.PixelShader.SetShaderResource(0, device.SelectionMaskResourceView);

            context.Draw(3, 0);
        }
        finally
        {
            isDrawingSelectionMask = false;
            device.SelectionMaskMode = false;
            context.PixelShader.SetShaderResource(0, null);
            device.SetDefaultTargers();
            device.SetCullModeNone();
            device.SetFillModeDefault();
            device.ApplyRasterState();
            device.SetDefaultDepthState();
            device.SetBlendStateAlphaBlend();
            device.UpdateAllStates();
        }
    }

    public ShaderResourceView whiteDefault;
    public ShaderResourceView arrowDefault;

    public void LoadTexture()
    {
        if (whiteDefault == null || (whiteDefault != null && whiteDefault.IsDisposed))
            whiteDefault = TextureRenderer.CreateWhiteDefault(device.Device);
        if (arrowDefault == null || (arrowDefault != null && arrowDefault.IsDisposed))
            arrowDefault = TextureRenderer.CreateArrowDefault(device.Device);
    }

    public SharpMesh Cube { get; private set; }
    public SharpMesh Cylinder { get; private set; }
    public SharpMesh Pyramid { get; private set; }
    public SharpMesh Sphere { get; private set; }
    public SharpMesh Plane { get; private set; }
    public SharpMesh Torus { get; private set; }
    public SharpMesh Cone { get; private set; }
    private SharpMesh cubeWireframe;
    private SharpMesh cylinderWireframe;
    private SharpMesh sphereWireframe;
    private bool drawingWidgetWireframe;
    private readonly Dictionary<float, SharpMesh> detectionSectors = new();
#if DEBUG
    public SharpMesh BoundingBox { get; private set; }
    public List<Vector3> boundingBoxVertices;
#endif

    public List<Vector3> cubeVertices;
    public List<RenderWareFile.Triangle> cubeTriangles;
    public List<Vector3> cylinderVertices;
    public List<RenderWareFile.Triangle> cylinderTriangles;
    public List<Vector3> pyramidVertices;
    public List<RenderWareFile.Triangle> pyramidTriangles;
    public List<Vector3> sphereVertices;
    public List<RenderWareFile.Triangle> sphereTriangles;
    public List<Vector3> planeVertices;
    public List<RenderWareFile.Triangle> planeTriangles;
    public List<Vector3> torusVertices;
    public List<RenderWareFile.Triangle> torusTriangles;
    public List<Vector3> coneVertices;
    public List<RenderWareFile.Triangle> coneTriangles;

    public void LoadModels()
    {
        if (disposed)
            throw new ObjectDisposedException(nameof(SharpRenderer));

        DisposeModels();
        try
        {
            Cube = CreateShapeMesh(WidgetShapes.Box(), out cubeVertices, out cubeTriangles, out cubeWireframe);
            Cylinder = CreateShapeMesh(WidgetShapes.Cylinder(), out cylinderVertices, out cylinderTriangles, out cylinderWireframe);
            Pyramid = CreateShapeMesh(WidgetShapes.Pyramid(), out pyramidVertices, out pyramidTriangles, out _);
            Sphere = CreateShapeMesh(WidgetShapes.Sphere(0.5f, 32, 16), out sphereVertices, out sphereTriangles, out _, createWireframe: false);
            CreateShapeMesh(WidgetShapes.Sphere(0.5f, 12, 6), out _, out _, out sphereWireframe, createSolid: false);
            Torus = CreateShapeMesh(WidgetShapes.Torus(), out torusVertices, out torusTriangles, out _);
            Cone = CreateShapeMesh(WidgetShapes.Cone(), out coneVertices, out coneTriangles, out _);

            CreatePlaneMesh();
#if DEBUG
            CreateBoundingBoxMesh();
#endif
            GizmoBase.VertexBuffer = SharpDX.Direct3D11.Buffer.Create(device.Device, BindFlags.VertexBuffer, [Vector3.Zero, Vector3.ForwardLH]);
            AssetCAM.CamVertexBuffer = SharpDX.Direct3D11.Buffer.Create(device.Device, BindFlags.VertexBuffer, [Vector3.Zero, Vector3.Up * 0.8f]);
        }
        catch
        {
            DisposeModels();
            throw;
        }
    }

    private SharpMesh CreateShapeMesh(ShapeGeometry shape, out List<Vector3> vertices,
        out List<RenderWareFile.Triangle> triangles, out SharpMesh wireframe,
        bool createSolid = true, bool createWireframe = true)
    {
        vertices = shape.Vertices;
        triangles = shape.Triangles;
        var vertexData = vertices.Select(v => new Vertex(v)).ToArray();
        wireframe = createWireframe && shape.WireframeIndices.Count != 0 ? SharpMesh.Create(device, vertexData,
            shape.WireframeIndices.ToArray(), SharpDX.Direct3D.PrimitiveTopology.LineList) : null;
        try
        {
            if (!createSolid)
                return null;
            var indices = triangles.SelectMany(t => new[] { (int)t.vertex1, t.vertex2, t.vertex3 }).ToArray();
            return SharpMesh.Create(device, vertexData, indices);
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

        BoundingBox = SharpMesh.Create(device, boundingBoxVertices.Select(v => new Vertex(v)).ToArray(), bboxLines.ToArray(), SharpDX.Direct3D.PrimitiveTopology.LineList);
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

        basicBuffer.UpdateValue(renderData);
        device.DeviceContext.VertexShader.SetConstantBuffer(0, basicBuffer.Buffer);
        basicShader.Apply();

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

        basicBuffer.UpdateValue(renderData);
        device.DeviceContext.VertexShader.SetConstantBuffer(0, basicBuffer.Buffer);
        basicShader.Apply();

        (drawingWidgetWireframe ? cubeWireframe : Cube).Draw(device);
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

        basicBuffer.UpdateValue(renderData);
        device.DeviceContext.VertexShader.SetConstantBuffer(0, basicBuffer.Buffer);
        basicShader.Apply();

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

        basicBuffer.UpdateValue(renderData);
        device.DeviceContext.VertexShader.SetConstantBuffer(0, basicBuffer.Buffer);
        basicShader.Apply();

        (drawingWidgetWireframe ? sphereWireframe : Sphere).Draw(device);
    }

    public void DrawDetectionSector(Matrix world, float fov)
    {
        if (!detectionSectors.TryGetValue(fov, out var mesh))
        {
            mesh = CreateShapeMesh(WidgetShapes.CylindricalSector(fov), out _, out _, out _, createWireframe: false);
            if (detectionSectors.Count >= 32)
            {
                var entry = detectionSectors.First();
                entry.Value.Dispose();
                detectionSectors.Remove(entry.Key);
            }
            detectionSectors.Add(fov, mesh);
        }

        renderData.worldViewProjection = world * viewProjection;
        renderData.Color = mvptColor;
        renderData.Color.W = WidgetAlpha;

        device.SetCullModeNone();
        device.ApplyRasterState();
        device.SetBlendStateAlphaBlend();
        device.DisableDepthBufferWrite();
        device.UpdateAllStates();

        basicBuffer.UpdateValue(renderData);
        device.DeviceContext.VertexShader.SetConstantBuffer(0, basicBuffer.Buffer);
        basicShader.Apply();

        mesh.Draw(device);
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

        basicBuffer.UpdateValue(renderData);
        device.DeviceContext.VertexShader.SetConstantBuffer(0, basicBuffer.Buffer);
        basicShader.Apply();

        (drawingWidgetWireframe ? sphereWireframe : Sphere).Draw(device);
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

        basicBuffer.UpdateValue(renderData);
        device.DeviceContext.VertexShader.SetConstantBuffer(0, basicBuffer.Buffer);
        basicShader.Apply();

        (drawingWidgetWireframe ? cylinderWireframe : Cylinder).Draw(device);
    }

    public void DrawPlane(Matrix world, bool isSelected, uint textureAssetID, Vector3 uvAnimOffset)
    {
        UvAnimRenderData renderData;
        renderData.worldViewProjection = world * viewProjection;
        renderData.Color = isSelected ? selectedColor : Vector4.One;
        renderData.UvAnimOffset = (Vector4)uvAnimOffset;

        tintedBuffer.UpdateValue(renderData);
        device.DeviceContext.VertexShader.SetConstantBuffer(0, tintedBuffer.Buffer);
        tintedShader.Apply();

        device.DeviceContext.PixelShader.SetShaderResource(0, Program.TextureManager.GetTextureFromDictionary(textureAssetID));

        Plane.Draw(device);
    }

    public void DrawPlaneText(Matrix world, bool isSelected, Vector3 uvAnimOffset, ShaderResourceView texture = null)
    {
        UvAnimRenderData renderData;
        renderData.worldViewProjection = world * viewProjection;
        renderData.Color = isSelected ? selectedColor : Vector4.One;
        renderData.UvAnimOffset = (Vector4)uvAnimOffset;

        tintedBuffer.UpdateValue(renderData);
        device.DeviceContext.VertexShader.SetConstantBuffer(0, tintedBuffer.Buffer);
        tintedShader.Apply();

        texture ??= whiteDefault;

        device.DeviceContext.PixelShader.SetShaderResource(0, texture);

        Plane.Draw(device);
    }

    public List<SharpDX.Direct3D11.Buffer> completeVertexBufferList = new List<SharpDX.Direct3D11.Buffer>();

    public void DrawSpline(SharpDX.Direct3D11.Buffer VertexBuffer, int vertexCount, Matrix world, Vector4 color, bool lineList)
    {
        renderData.worldViewProjection = world * viewProjection;
        renderData.Color = color;

        basicBuffer.UpdateValue(renderData);
        device.DeviceContext.VertexShader.SetConstantBuffer(0, basicBuffer.Buffer);
        basicShader.Apply();

        device.DeviceContext.InputAssembler.PrimitiveTopology =
            lineList ? SharpDX.Direct3D.PrimitiveTopology.LineList : SharpDX.Direct3D.PrimitiveTopology.LineStrip;
        device.DeviceContext.InputAssembler.SetVertexBuffers(0, new VertexBufferBinding(VertexBuffer, 12, 0));
        device.DeviceContext.Draw(vertexCount, 0);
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

        device.Clear(backgroundColor);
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

            var jspNodes = new List<(AssetJSP Asset, int AtomicIndex, xJSPNodeInfo[] NodeInfos)>();
            foreach (var a in Assets.GetRenderableJSPs())
            {
                if (!a.ShouldDraw(this))
                    continue;

                var model = a.GetRenderWareModelFile(Assets);
                var nodeInfos = Assets.GetFromJspNodeInfos(a.assetID);
                if (a.assetType == AssetType.JSP &&
                    model != null && nodeInfos != null && nodeInfos.Length == model.meshList.Count)
                {
#if DEBUG
                    TotalObjectsDrawn++;
#endif
                    for (int i = model.meshList.Count - 1; i >= 0; i--)
                        jspNodes.Add((a, i, nodeInfos));
                }
                else
                    a.Draw(this);
            }

            var orderedJspNodes = OrderJspNodes(jspNodes).ToList();
            foreach (var node in orderedJspNodes.Where(n => n.NodeInfos[n.AtomicIndex].sortOrder < 2))
                node.Asset.DrawNode(this, node.AtomicIndex, node.NodeInfos);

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

            foreach (var node in orderedJspNodes.Where(n => n.NodeInfos[n.AtomicIndex].sortOrder >= 2))
                node.Asset.DrawNode(this, node.AtomicIndex, node.NodeInfos);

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
        device.Font.Begin();
        device.Font.DrawString($"Draw Calls: {TotalDrawCalls}", 0, 0);
        device.Font.DrawString($"Vertices: {TotalVerticesDrawn}", 0, 20);
        device.Font.DrawString($"Frame Time (ms): {elapsedSeconds * 1000}", 0, 40);
        device.Font.DrawString($"Objects: {TotalObjectsDrawn}", 0, 60);
        device.Font.DrawString($"Atomics: {TotalAtomicsDrawn}", 0, 80);
        for (int i = 0; i < debugSelectedObjects.Count; i++)
            device.Font.DrawString(debugSelectedObjects[i], 1000, i * 15);
        device.Font.End();
#endif
        device.SetCullModeNone();
        device.ApplyRasterState();
        device.SetBlendStateAlphaBlend();
        device.UpdateAllStates();

        Program.MainForm.gizmoManager.RenderGizmos(this);
        Program.MainForm.markerConnector.Draw(this);

        device.Present();
    }

    public void RunMainLoop(Control control)
    {
        try
        {
            using (var loop = new RenderLoop(control))
                while (loop.NextFrame())
                    MainLoop(control.Size);
        }
        finally
        {
            Dispose();
        }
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
        Utilities.Dispose(ref cubeWireframe);
        Utilities.Dispose(ref cylinderWireframe);
        Utilities.Dispose(ref sphereWireframe);
        foreach (var mesh in detectionSectors.Values)
            mesh.Dispose();
        detectionSectors.Clear();
#if DEBUG
        BoundingBox?.Dispose();
        BoundingBox = null;
#endif
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;

        SoundUtility_vgmstream.Dispose();
        Program.TextureManager?.DisposeTextures();
        Utilities.Dispose(ref arrowDefault);
        Utilities.Dispose(ref whiteDefault);
        DisposeModels();

        basicBuffer?.Dispose();
        basicShader?.Dispose();
        defaultBuffer?.Dispose();
        defaultShader?.Dispose();
        tintedBuffer?.Dispose();
        tintedShader?.Dispose();
        fogLightBuffer?.Dispose();
        fogLightShader?.Dispose();
        fogLightDualShader?.Dispose();
        jspBuffer?.Dispose();
        jspShader?.Dispose();
        jspDualShader?.Dispose();
        outlineBuffer?.Dispose();
        Utilities.Dispose(ref outlineVertexShader);
        Utilities.Dispose(ref outlinePixelShader);

        foreach (SharpMesh mesh in RenderWareModelFile.completeMeshList)
            mesh?.Dispose();
        RenderWareModelFile.completeMeshList.Clear();

        foreach (var buffer in completeVertexBufferList)
            buffer?.Dispose();
        completeVertexBufferList.Clear();

        device?.Dispose();
    }
}
