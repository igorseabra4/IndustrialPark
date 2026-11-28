# Industrial Park graphics modernization plan

## Implementation status

The initial Windows integration now uses SDL3 GPU with embedded HLSL shader strings and runtime shadercross compilation. SharpDX math remains in use, as requested; the randomizer no longer references the SharpDX Direct3D packages. The original plan below records the earlier proposed gates and is not a statement that they have all been met.

On the tested Windows machine, GPU readback probes passed with both Direct3D 12 and Vulkan, and representative GameCube, PS2 and Xbox scenes opened. A packaged build was exercised with resize and minimize/restore on both backends. These checks do not establish visual parity or hardware compatibility; interactive review of selection, widgets, lighting, UI and other scene features is still needed.

The Display > Graphics Backend menu selects Automatic, Direct3D 12 or Vulkan for the next launch. Explicit selections override the SDL GPU driver environment hint and report an error if the requested backend cannot be created.

The SDL renderer reuses the last pipeline lookup and unchanged resource bindings within a render pass. Bindings are reset on pass and pipeline changes. On one saved GameCube scene with VSync disabled, these changes reduced CPU-side scene time; broader performance and visual comparisons remain necessary.

The application still requires Windows and WinForms. Linux, macOS, Metal, older GPUs and clean-machine deployment have not been verified. Clamp-to-border sampling is emulated for linear filtering; anisotropic border sampling is unsupported and explicitly rejected. Direct3D 11 image comparisons, broad mip-transition testing and performance comparisons remain outstanding.

## Goal and scope

Replace the old SharpDX/Direct3D 11 renderer with a maintainable, modern renderer that can run on Windows, Linux and macOS, while preserving Industrial Park's existing rendering and editing behavior. Prototype SDL3 GPU through a suitable C# binding first; its native GPU backends include Direct3D 12, Vulkan and Metal. This is a candidate, not an irrevocable selection: WinForms embedding, rendering parity, hardware support and deployment must pass the gates below.

The current application remains Windows-only: it targets `net10.0-windows` and uses WinForms. A portable renderer and standalone test host do **not** make the complete application cross-platform. A UI migration, non-graphics portability work, new texture decoding or encoding, and an indefinite dual-renderer architecture are outside this plan. Keep current Windows functionality during migration.

## Original starting point

- `IndustrialPark/IndustrialPark.csproj` references SharpDX and targets WinForms. `IndustrialPark/MainForm/MainForm.cs` constructs `SharpRenderer` against `renderPanel` and starts its render loop; `IndustrialPark/SharpDX/SharpDevice.cs` owns a Direct3D 11 swapchain attached to that control.
- `IndustrialPark/SharpDX/SharpRenderer.cs`, `SharpMesh.cs`, `SharpSubSet.cs`, `SharpShader.cs`, `SharpBuffer.cs`, `VertexTypes.cs` and `RenderWareModelFile.cs` contain rendering, GPU objects, geometry and material state. In the same directory, `TextureManager.cs` and `TextureRenderer.cs` hold GPU views and upload decoded BGRA mipmaps.
- SharpDX math and geometry also appear in asset logic, camera, picking, gizmos and import/export, not just rendering. `IndustrialPark/Other/ProjectJson.cs` persists SharpDX math/color values, so changing types can affect existing project files. `IndustrialParkRandomizer` also references SharpDX and needs an independent dependency audit.
- Shaders in `IndustrialPark/Resources/SharpDX/` are compiled at runtime. Their data layouts, including `IndustrialPark/SharpDX/RenderData/`, have to remain consistent across backends. `IndustrialParkTest/RenderDataLayoutTests.cs` provides an existing layout test.
- Texture paths already use native decoding where supported, retain an external converter fallback, and upload all available mipmaps. Do not remove the fallback or change image encoding as part of graphics migration.

Paths in this document are relative to the repository root unless otherwise indicated.

## Candidate evaluation

1. **Prototype SDL3 GPU first.** Compare available C# bindings, including SDL3-CS alternatives, for maintenance, SDL version compatibility, license, safe lifetime/thread behavior, API coverage, native runtime packaging and supported runtime identifiers. Pin tested versions only after evaluation. SDL3 GPU is a renderer API rather than a UI replacement.
2. Verify the actual host, not just a standalone SDL window: wrap the existing WinForms panel HWND, claim it for GPU use, and establish who owns the native handle. SDL requires window claiming on the window-creation thread. Test event-loop coexistence, input/focus, resizing, DPI changes, minimized/zero-size surfaces, destruction/recreation, synchronization, vsync and errors. Do not assume wrapping a panel works merely because SDL can wrap an HWND.
3. Use a separate portable harness to exercise the same renderer on Linux and macOS, using the native backend and real GPU on each. A standalone host proves renderer portability, not application portability. Record adapters, drivers, OS versions, SDL backend, formats, supported line modes, texture features and limits.
4. Compare alternatives if SDL3 fails a gate or makes compatibility unacceptable: OpenTK/OpenGL, whose WinForms GLControl makes embedding attractive but whose OpenGL backend is deprecated by Apple; or a WebGPU-based solution, which requires separate verification of native packaging, surface integration, shader translation and wireframe support. A maintained Veldrid fork may also be assessed, but upstream Veldrid is not an automatically safe default. Compare total project maintenance and licensing, not just API names.
5. Before choosing the final backend or dropping D3D11, report tested compatibility against the current D3D11 feature-level 11_0 baseline. D3D12 and Vulkan have their own OS, driver and hardware requirements; do not assume equal coverage. Ask the user to decide how to handle unsupported older Windows hardware after seeing the results, including whether a temporary D3D11 path or another backend is warranted. If no candidate meets the gates, stop and report evidence rather than silently degrading.

## Phased implementation

### 1. Inventory and reference baseline

- Map all GPU-specific and SharpDX math references, including public signatures, application services, serialization and randomizer dependencies. Separate those that require a GPU abstraction from math-only use; identify the minimal project boundaries rather than introducing a generic engine.
- Record repeatable Windows reference scenes and camera/settings state before changing the renderer. Include representative game archive samples, models and JSP/BSP, textures with different mip levels and addressing modes, transparency, PIPT, lighting/fog, selected objects, UI rendering, widgets and gizmos. Read the corpus only; place any captures and fixtures in the workspace or session storage.
- Capture reference screenshots and frame timing with identical viewport sizes, render settings and known vsync state. Record CPU/GPU, driver, runtime, warmup and repeated-run variability; compare like-for-like on the same hardware.
- Document existing shader bindings, layouts, matrix conventions, pass ordering, blend/depth/cull states and texture resource ownership.

### 2. Prototype and selection gate

- Build a minimal Windows WinForms-panel prototype and a portable Linux/macOS test host. Exercise each candidate's native presentation, resource allocation/disposal, indexed triangles/strips and line lists, texture mipmaps/samplers, depth, transparency, offscreen render targets and selection outline.
- Prove real shader compilation and binding on Direct3D 12, Vulkan and Metal, not merely startup. Check SDL shader register spaces and consecutive binding rules for each shader stage. Evaluate reproducible build-time generation through SDL_shadercross or another supported toolchain, including the necessary shader compilers and Metal artifact generation. Confirm the packaged artifacts actually load on each backend.
- Test repeated resize, minimize/restore, handle recreation, focus/input, thread requirements and GPU failure reporting. A failed initialization must explain the backend and reason; no silent success-shaped fallback.
- Present results, binding recommendation, tested compatibility and unresolved limitations to the user. Get an explicit decision on backend and older-hardware support before replacing production code.

### 3. Establish renderer and host boundaries

- Extract a cross-platform rendering core and a small host boundary for native window/surface, physical dimensions, lifecycle and frame scheduling, driven by the existing WinForms control on Windows and by the test host elsewhere. SDL objects and GPU-specific types stay behind the backend boundary; asset and UI code should not need native GPU handles. Avoid duplicating entire renderer implementations just to introduce interfaces.
- Replace SharpDX math where it crosses the renderer boundary using appropriate portable types, such as `System.Numerics` where semantics match, plus explicit geometry/intersection helpers where necessary. Check matrix multiplication order, handedness, row/column conventions, projection and depth range, quaternion behavior, frustum planes, rays, picking and bounding volumes.
- Preserve `ProjectJson` serialization and deserialization compatibility with existing saved projects and representative vector/color JSON fixtures. Adapt dependent asset, gizmo, import/export and randomizer code; do not change file formats as a side effect.

### 4. Port rendering and resources

- Port scene submission, buffers and pipelines in `SharpRenderer`, `SharpDevice`, `SharpMesh`, `SharpSubSet`, `SharpBuffer` and `RenderWareModelFile`; preserve material subsets, indexed topology and strips, vertex data, sorting and state transitions. Map PIPT blend modes, both culling passes, depth writes and alpha discard explicitly.
- Port all existing shader variants and `RenderData` layouts. Validate byte offsets and packing, arrays and booleans, vertex formats, shader binding slots, matrix transposition, clipping, texture orientation, BGRA channel order, color space and alpha semantics. Port the offscreen selection mask and fullscreen outline; explicitly validate edge texel reads and backend differences in out-of-bounds behavior.
- Preserve model display, fog and lights, vertex colors, texture animation, global triangle wireframe, quad-edge wireframe widgets, selected filled overlays, splines, camera, picking, gizmos and UI mode. Keep the existing generated default textures and shape geometry.
- Upload every decoded mip level and preserve sampler address modes and current filtering/anisotropy behavior. Preserve texture replacement, batched updates and deferred disposal until no submitted work uses the resources. Avoid repeated decoding, unnecessary readbacks and copies. Leave PNG export, existing external decoder fallback and image-to-native encoding behavior unchanged.
- Define ownership and destruction for device, swapchain, buffers, pipelines, textures and in-flight work, including failed initialization and device loss. Handle unavailable surface/present modes explicitly. Preserve debug text behavior or supply an equivalent debug-only overlay without making Direct2D/DirectWrite a portable-renderer dependency.

### 5. Verify, package and retire

- Run portable CPU tests for math, geometry, intersections/picking and JSON compatibility; retain and extend render-data layout tests. Add focused GPU conformance tests for shader outputs, channels/alpha, sampler behavior, mip levels, selection masks, depth, blend and culling.
- Compare reproducible reference renders on Windows, Linux and macOS. Initial automated target: per scene, at least 99% of corresponding RGBA pixels within 4/255 per channel, and mean absolute channel error at most 1/255, with no crop or blanket edge exclusion. Verify visibly important regions and object presence separately, so a small missing object cannot hide inside the 1%. Capture and investigate differences; if repeated reference runs demonstrate rasterization variance beyond these provisional limits, document and agree on a narrowly justified threshold before acceptance, rather than weakening checks silently.
- Test interaction end-to-end: texture replacement and animation, selection/picking, widget and gizmo manipulation, panel focus/input, DPI, resize, minimize/restore, repeated opening/closing and shutdown. Test GPU errors and resource lifetimes. CI software rendering is useful but is not a substitute for real GPU checks on all three platforms.
- Compare representative workload performance on the same Windows hardware and drivers, with vsync disabled where supported, fixed scenes and viewport, warmup and repeated runs. Initial regression triggers are >10% slower median frame time or >15% slower p95 frame time, scene-load time or peak GPU memory versus the baseline; investigate and resolve or obtain explicit acceptance for any measured exception. Record variance and distinguish driver differences from code regressions.
- Package tested managed bindings, native libraries and backend shader artifacts by runtime identifier. Verify clean-machine Windows release packaging in `.github/scripts/package-release.ps1` and portable harness deployment on Linux/macOS. Surface missing runtime/backend/driver errors with actionable diagnostics.
- Remove obsolete SharpDX GPU packages, runtime shader compilation and implementation only after feature parity, compatibility decision, resource-lifetime checks and deployment acceptance. Remove remaining SharpDX math references only after all dependent projects and serialization tests pass. Do not remove Direct3D 11 support prematurely if the agreed compatibility decision requires it.

## Separate application portability inventory

After renderer feasibility is established, prepare a separate UI/tooling plan. Inventory WinForms and `net10.0-windows`, `System.Drawing.Common`, Win32 Shell/User32 and updater integration; Windows-only converter executables including txdgen fallback and encoding, audio/FSBank/vgmstream tools, RenderWare executables, native Assimp and other binaries; emulator integration; runtime identifiers and distribution. Validate actual replacements and licenses. No claim of Linux/macOS application support until these are resolved and the full application is tested.

## Acceptance and decisions

- **Prototype gate:** working panel-hosted Windows prototype and real Linux/macOS host, tested core GPU features and shaders, capability/compatibility report, and explicit backend/older-Windows decision.
- **Migration gate:** scene and interaction parity, numeric/image/behavior and lifecycle checks passing on each platform's tested backend, no unexplained performance regressions, and compatible saved projects and texture workflows.
- **Release gate:** clean Windows packaging, portable test-host packaging for Linux/macOS, explicit unsupported-hardware diagnostics, and removal of SharpDX only as permitted by the compatibility decision.
- If real Linux or macOS hardware is unavailable, state that validation is incomplete and retain the release gate; do not substitute a build or software render for a verified native GPU run.

## Sources

- [SDL3 GPU API](https://wiki.libsdl.org/SDL3/CategoryGPU), [window wrapping properties](https://wiki.libsdl.org/SDL3/SDL_CreateWindowWithProperties), [window claim and thread requirements](https://wiki.libsdl.org/SDL3/SDL_ClaimWindowForGPUDevice), [shader binding conventions](https://wiki.libsdl.org/SDL3/SDL_CreateGPUShader), and [SDL_shadercross](https://github.com/libsdl-org/SDL_shadercross).
- [SDL3-CS binding](https://github.com/edwardgushchin/SDL3-CS) and [alternative SDL3-CS binding](https://github.com/flibitijibibo/SDL3-CS).
- [OpenTK](https://github.com/opentk/opentk), [WinForms GLControl](https://github.com/opentk/GLControl), [Apple OpenGL deprecation](https://developer.apple.com/opengl/), [Silk.NET](https://github.com/dotnet/Silk.NET), and [Veldrid](https://github.com/veldrid/veldrid).
- [WinForms overview](https://learn.microsoft.com/en-us/dotnet/desktop/winforms/overview/) and [System.Drawing.Common Windows-only support](https://learn.microsoft.com/en-us/dotnet/core/compatibility/core-libraries/6.0/system-drawing-common-windows-only).
