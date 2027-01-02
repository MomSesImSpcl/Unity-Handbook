using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

namespace MomSesImSpcl.Utilities.URP
{
    /// <summary>
    /// Shadows of spot and point lights that stand still: static casters are drawn once per lamp, in every frame only the moving casters on top. <br/>
    /// Add <b>one</b> component to the scene, choose the layers of everything that moves, and leave Additional Lights > Cast Shadows on in the URP Asset. It takes over all spot and point lights with shadows and gives them back when it is disabled. <br/>
    /// It does not notice static objects that change (<see cref="Redraw"/>), new movers (<see cref="AddMover"/>), new lamps or scenes (<see cref="Refresh"/>). <br/>
    /// A lamp that moves or changes range or cone is redrawn by itself, but costs its static casters again: animate the intensity of a flame, not its range. <br/>
    /// <i>For realtime lights in Forward and Forward+. On OpenGL ES the lamps keep the shadows of URP.</i>
    /// </summary>
    /// <remarks>
    /// Performance: no allocation per frame once its lists have grown. A frame costs the moving casters in range of the lamps in view, and a copy of the atlas when something has changed. <see cref="Refresh"/> searches the whole scene and allocates.
    /// </remarks>
    public sealed class CachedLampShadows : MonoBehaviour
    {
        #region Types
        /// <summary>
        /// One submesh of a renderer that casts a shadow.
        /// </summary>
        private struct Caster
        {
            #region Fields
            /// <summary>
            /// The renderer.
            /// </summary>
            public Renderer Renderer;
            /// <summary>
            /// The material of the submesh.
            /// </summary>
            public Material Material;
            /// <summary>
            /// Index of the submesh.
            /// </summary>
            public int Submesh;
            /// <summary>
            /// Index of the ShadowCaster pass.
            /// </summary>
            public int Pass;
            /// <summary>
            /// Bounds in this frame.
            /// </summary>
            public Bounds Bounds;
            #endregion
        }

        /// <summary>
        /// One shadow map: a spot light has one, a point light six.
        /// </summary>
        private sealed class Face
        {
            #region Fields
            /// <summary>
            /// Index of its tile in the atlas; <c>-1</c> without one.
            /// </summary>
            public int Tile = -1;
            /// <summary>
            /// The tile in texels.
            /// </summary>
            public Rect Viewport;
            /// <summary>
            /// World to view matrix.
            /// </summary>
            public Matrix4x4 View;
            /// <summary>
            /// World to atlas matrix.
            /// </summary>
            public Matrix4x4 ToAtlas;
            /// <summary>
            /// The planes of its frustum.
            /// </summary>
            public readonly Plane[] Planes = new Plane[6];
            #endregion
        }

        /// <summary>
        /// A light that was taken over, and its state when it was drawn.
        /// </summary>
        private sealed class Lamp
        {
            #region Fields
            /// <summary>
            /// The light.
            /// </summary>
            public Light Light;
            /// <summary>
            /// Its shadow setting before it was taken over.
            /// </summary>
            public LightShadows Shadows;
            /// <summary>
            /// Its shadow maps: one for a spot light, six for a point light.
            /// </summary>
            public Face[] Faces;
            /// <summary>
            /// Its pose when it was drawn.
            /// </summary>
            public Matrix4x4 Pose;
            /// <summary>
            /// The projection of its faces.
            /// </summary>
            public Matrix4x4 Projection;
            /// <summary>
            /// Its position when it was drawn.
            /// </summary>
            public Vector3 Position;
            /// <summary>
            /// Its range when it was drawn.
            /// </summary>
            public float Range;
            /// <summary>
            /// Its cone when it was drawn.
            /// </summary>
            public float Angle;
            /// <summary>
            /// Slope bias for the casters.
            /// </summary>
            public float SlopeBias;
            /// <summary>
            /// Depth and normal bias for the casters.
            /// </summary>
            public Vector4 Bias;
            /// <summary>
            /// Quality of soft shadows, 1 to 3; 0 for hard ones.
            /// </summary>
            public int Quality;
            /// <summary>
            /// The static casters have to be drawn again.
            /// </summary>
            public bool Redraw = true;
            #endregion
        }

        /// <summary>
        /// Draws the shadows, or hands them to the shaders.
        /// </summary>
        private sealed class ShadowPass : ScriptableRenderPass
        {
            #region Types
            /// <summary>
            /// Carries the values from recording to execution.
            /// </summary>
            private sealed class PassData
            {
                #region Fields
                /// <summary>
                /// The component.
                /// </summary>
                public CachedLampShadows Owner;
                /// <summary>
                /// The lights in view.
                /// </summary>
                public NativeArray<VisibleLight> Lights;
                /// <summary>
                /// Index of the main light.
                /// </summary>
                public int MainLight;
                /// <summary>
                /// Position of the camera.
                /// </summary>
                public Vector3 Eye;
                /// <summary>
                /// The shadow distance; 0 when the camera renders no shadows.
                /// </summary>
                public float Distance;
                /// <summary>
                /// Fade at the shadow distance.
                /// </summary>
                public Vector4 Fade;
                #endregion
            }
            #endregion

            #region Fields
            /// <summary>
            /// The component.
            /// </summary>
            public CachedLampShadows Owner;
            /// <summary>
            /// True to draw, false to hand over.
            /// </summary>
            public bool Draws;
            #endregion

            #region Methods
            /// <inheritdoc/>
            public override void RecordRenderGraph(RenderGraph _RenderGraph, ContextContainer _FrameData)
            {
                var _camera = _FrameData.Get<UniversalCameraData>();
                var _lights = _FrameData.Get<UniversalLightData>();
                using var _builder = _RenderGraph.AddUnsafePass<PassData>(this.Draws ? "Draw cached lamp shadows" : "Bind cached lamp shadows", out var _data);
                _data.Owner = this.Owner;
                _data.Lights = _lights.visibleLights;
                _data.MainLight = _lights.mainLightIndex;
                _data.Eye = _camera.worldSpaceCameraPos;
                _data.Distance = _camera.maxShadowDistance; // 0 when the camera renders no shadows
                // ShadowUtils.GetScaleAndBiasForLinearDistanceFade
                float _end = Mathf.Max(_data.Distance * _data.Distance, .01f), _keep = 1 - Mathf.Max(UniversalRenderPipeline.asset.cascadeBorder, .001f), _start = _end * _keep * _keep;
                _data.Fade = new Vector4(1 / (_end - _start), -_start / (_end - _start));

                var _atlas = _RenderGraph.ImportTexture(this.Owner.liveHandle);
                _builder.UseTexture(_atlas, this.Draws ? AccessFlags.Write : AccessFlags.Read);
                _builder.AllowPassCulling(false);
                _builder.AllowGlobalStateModification(true);

                if (this.Draws)
                {
                    _builder.SetRenderFunc(static (PassData _D, UnsafeGraphContext _C) => _D.Owner.Draw(CommandBufferHelpers.GetNativeCommandBuffer(_C.cmd), _D.Lights, _D.MainLight, _D.Eye, _D.Distance));
                    return;
                }

                _FrameData.Get<UniversalResourceData>().additionalShadowsTexture = _atlas;
                _builder.SetGlobalTextureAfterPass(_atlas, atlasId);
                _builder.SetRenderFunc(static (PassData _D, UnsafeGraphContext _C) => _D.Owner.Bind(CommandBufferHelpers.GetNativeCommandBuffer(_C.cmd), _D.Fade));
            }
            #endregion
        }
        #endregion

        #region Inspector Fields
        [EditorTooltip("CachedLampShadows.shader. Serialized, so that builds include it.")]
        [SerializeField] private Shader shader;
        [EditorTooltip("Layers of everything that moves. Skinned meshes always count as moving.")]
        [SerializeField] private LayerMask movingLayers;
        [EditorTooltip("Edge of one shadow map in texels: 128, 256, 512 or 1024. A spot light uses one, a point light six.")]
        [SerializeField] private int tileSize = 256;
        [EditorTooltip("Edge of the atlas. 4096 with 256 texels has room for 42 point lights in view and costs 64 MB.")]
        [SerializeField] private int atlasSize = 4096;
        [EditorTooltip("For lights whose Soft Shadows Quality is Use Pipeline Settings.")]
        [SerializeField] private SoftShadowQuality softQuality = SoftShadowQuality.Medium;
        #endregion

        #region Fields
        /// <summary>
        /// The shadow atlas that the lit shaders read.
        /// </summary>
        private static readonly int atlasId = Shader.PropertyToID("_AdditionalLightsShadowmapTexture");
        /// <summary>
        /// The constant buffer with the matrices and parameters of all lamps.
        /// </summary>
        private static readonly int constantsId = Shader.PropertyToID("AdditionalLightShadows");
        /// <summary>
        /// Size of the atlas.
        /// </summary>
        private static readonly int atlasSizeId = Shader.PropertyToID("_AdditionalShadowmapSize");
        /// <summary>
        /// First half of the offsets for soft shadows.
        /// </summary>
        private static readonly int offset0Id = Shader.PropertyToID("_AdditionalShadowOffset0");
        /// <summary>
        /// Second half of the offsets for soft shadows.
        /// </summary>
        private static readonly int offset1Id = Shader.PropertyToID("_AdditionalShadowOffset1");
        /// <summary>
        /// Fade at the shadow distance.
        /// </summary>
        private static readonly int fadeId = Shader.PropertyToID("_AdditionalShadowFadeParams");
        /// <summary>
        /// Depth and normal bias for the casters.
        /// </summary>
        private static readonly int biasId = Shader.PropertyToID("_ShadowBias");
        /// <summary>
        /// Position of the lamp for the casters.
        /// </summary>
        private static readonly int lightPositionId = Shader.PropertyToID("_LightPosition");
        /// <summary>
        /// Shadow parameters of a light without shadow.
        /// </summary>
        private static readonly Vector4 noShadow = new(0, 0, 0, -1);
        /// <summary>
        /// Order of CubeMapFaceID in the shader library.
        /// </summary>
        private static readonly Vector3[] faceDirections = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
        /// <summary>
        /// All lamps that were taken over.
        /// </summary>
        private readonly Dictionary<Light, Lamp> lamps = new();
        /// <summary>
        /// Casters that do not move.
        /// </summary>
        private readonly List<Caster> still = new();
        /// <summary>
        /// Casters that move.
        /// </summary>
        private readonly List<Caster> moving = new();
        /// <summary>
        /// The static casters in range of the lamp that is drawn.
        /// </summary>
        private readonly List<Caster> inRange = new();
        /// <summary>
        /// The lamps in view, with their distance and their index in the shader.
        /// </summary>
        private readonly List<(float distance, int index, Lamp lamp)> visible = new();
        /// <summary>
        /// Buffer for the materials of a renderer.
        /// </summary>
        private readonly List<Material> materials = new();
        /// <summary>
        /// Casters: the light is a spot or point light.
        /// </summary>
        private GlobalKeyword punctualKeyword;
        /// <summary>
        /// Lit shaders: lamps have shadows.
        /// </summary>
        private GlobalKeyword shadowKeyword;
        /// <summary>
        /// Lit shaders: shadows can be soft.
        /// </summary>
        private GlobalKeyword softKeyword;
        /// <summary>
        /// Per tile the face that is drawn there.
        /// </summary>
        private Face[] tileOwner;
        /// <summary>
        /// Per tile the frame in which it was used last.
        /// </summary>
        private int[] tileFrame;
        /// <summary>
        /// Content of <see cref="constantBuffer"/>.
        /// </summary>
        private Vector4[] constants;
        /// <summary>
        /// The constant buffer <c>AdditionalLightShadows</c>.
        /// </summary>
        private GraphicsBuffer constantBuffer;
        /// <summary>
        /// Clears a tile.
        /// </summary>
        private Material material;
        /// <summary>
        /// The static casters alone.
        /// </summary>
        private RenderTexture staticAtlas;
        /// <summary>
        /// The static casters with the moving ones on top, which the shaders read.
        /// </summary>
        private RenderTexture liveAtlas;
        /// <summary>
        /// <see cref="liveAtlas"/> for the render graph.
        /// </summary>
        private RTHandle liveHandle;
        /// <summary>
        /// Draws the casters.
        /// </summary>
        private ShadowPass drawPass;
        /// <summary>
        /// Hands the atlas to the shaders.
        /// </summary>
        private ShadowPass bindPass;
        /// <summary>
        /// The live atlas holds more or less than the static casters.
        /// </summary>
        private bool liveDirty;
        /// <summary>
        /// The warning about missing room was given.
        /// </summary>
        private bool warned;
        /// <summary>
        /// At least one lamp in view has a shadow.
        /// </summary>
        private bool anyShadow;
        #endregion

        #region Methods
        /// <summary>
        /// Finds the shader when the component is added in the Editor.
        /// </summary>
        private void Reset() => this.shader = Shader.Find("Hidden/CachedLampShadows");

        /// <summary>
        /// Checks the settings, creates the atlases and takes the lamps over.
        /// </summary>
        private void OnEnable()
        {
            if (this.shader == null)
            {
                Debug.LogError("CachedLampShadows: assign CachedLampShadows.shader.", this);
                return;
            }

            if (SystemInfo.copyTextureSupport == CopyTextureSupport.None)
            {
                Debug.LogError("CachedLampShadows: this graphics API cannot copy textures.", this);
                return;
            }

            if (SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3 && Application.platform != RuntimePlatform.WebGLPlayer)
            {
                // URP's shaders have no constant buffer for lamp shadows there (GLES3.hlsl, LIGHT_SHADOWS_NO_CBUFFER), so the values would never arrive.
                Debug.LogWarning("CachedLampShadows: not possible on OpenGL ES, the lamps keep the shadows of URP.", this);
                return;
            }

            if (this.tileSize < 1 || this.atlasSize < this.tileSize)
            {
                Debug.LogError("CachedLampShadows: Atlas Size must be at least Tile Size, and both above 0.", this);
                return;
            }

            if (!UniversalRenderPipeline.asset.supportsAdditionalLightShadows)
            {
                Debug.LogWarning("CachedLampShadows: Additional Lights > Cast Shadows is off in the URP Asset, a build has no shader for these shadows.", this);
            }

            foreach (var _data in UniversalRenderPipeline.asset.rendererDataList)
            {
                if (_data is UniversalRendererData { renderingMode: RenderingMode.Deferred or RenderingMode.DeferredPlus } _deferred)
                {
                    Debug.LogWarning($"CachedLampShadows: {_data.name} uses {_deferred.renderingMode}. Only Forward and Forward+ show these shadows correctly.", this);
                }
            }

            this.material = CoreUtils.CreateEngineMaterial(this.shader);
            this.punctualKeyword = GlobalKeyword.Create(ShaderKeywordStrings.CastingPunctualLightShadow);
            this.shadowKeyword = GlobalKeyword.Create(ShaderKeywordStrings.AdditionalLightShadows);
            this.softKeyword = GlobalKeyword.Create(ShaderKeywordStrings.SoftShadows);
            int _tiles = this.atlasSize / this.tileSize * (this.atlasSize / this.tileSize), _lights = UniversalRenderPipeline.maxVisibleAdditionalLights;
            this.tileOwner = new Face[_tiles];
            this.tileFrame = new int[_tiles];
            this.constants = new Vector4[_lights * 5]; // cbuffer AdditionalLightShadows: a matrix per shadow map, then a vector per light
            this.constantBuffer = new GraphicsBuffer(GraphicsBuffer.Target.Constant, this.constants.Length, 16);
            this.staticAtlas = this.CreateAtlas("Cached lamp shadows, static", ShadowSamplingMode.None);
            this.liveAtlas = this.CreateAtlas("Cached lamp shadows", ShadowSamplingMode.CompareDepths);
            this.liveHandle = RTHandles.Alloc(this.liveAtlas);
            // Drawing changes the camera matrices, URP sets them after BeforeRendering. Binding must follow URP's own shadow passes.
            this.drawPass = new ShadowPass { Owner = this, Draws = true, renderPassEvent = RenderPassEvent.BeforeRendering };
            this.bindPass = new ShadowPass { Owner = this, renderPassEvent = RenderPassEvent.AfterRenderingShadows };
            this.Refresh();
            RenderPipelineManager.beginCameraRendering += this.Enqueue;
        }

        /// <summary>
        /// Gives the lamps back to URP and frees everything.
        /// </summary>
        private void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= this.Enqueue;

            foreach (var _lamp in this.lamps.Values)
            {
                if (_lamp.Light != null)
                {
                    _lamp.Light.shadows = _lamp.Shadows;
                }
            }

            this.lamps.Clear();
            Shader.SetGlobalConstantBuffer(constantsId, (ComputeBuffer)null, 0, 0);
            this.constantBuffer?.Dispose();
            this.liveHandle?.Release();
            CoreUtils.Destroy(this.staticAtlas);
            CoreUtils.Destroy(this.liveAtlas);
            CoreUtils.Destroy(this.material);
            this.material = null;
        }

        /// <summary>
        /// Creates a shadow atlas.
        /// </summary>
        /// <param name="_Label">Name of the texture.</param>
        /// <param name="_Sampling">How shaders read it.</param>
        /// <returns>The atlas.</returns>
        private RenderTexture CreateAtlas(string _Label, ShadowSamplingMode _Sampling)
        {
            var _atlas = new RenderTexture(new RenderTextureDescriptor(this.atlasSize, this.atlasSize, GraphicsFormat.None, GraphicsFormatUtility.GetDepthStencilFormat(16, 0)) { shadowSamplingMode = _Sampling }) { name = _Label };
            _atlas.Create();
            return _atlas;
        }

        /// <summary>
        /// Searches lamps and casters again and redraws everything. For new lamps, a loaded scene, many changes at once.
        /// </summary>
        public void Refresh()
        {
            if (this.material == null)
            {
                return; // switched off or not possible here: URP keeps the lamps
            }

            this.still.Clear();
            this.moving.Clear();

            foreach (var _gone in new List<Light>(this.lamps.Keys))
            {
                if (_gone == null)
                {
                    this.lamps.Remove(_gone);
                }
            }

            var _lowerLods = new HashSet<Renderer>();

            foreach (var _group in FindObjectsByType<LODGroup>(FindObjectsInactive.Exclude))
            {
                var _lods = _group.GetLODs();

                for (var _i = 1; _i < _lods.Length; _i++)
                {
                    _lowerLods.UnionWith(_lods[_i].renderers);
                }

                if (_lods.Length > 0)
                {
                    _lowerLods.ExceptWith(_lods[0].renderers);
                }
            }

            foreach (var _r in FindObjectsByType<Renderer>(FindObjectsInactive.Exclude))
            {
                if (!_lowerLods.Contains(_r))
                {
                    this.AddCaster(_r is SkinnedMeshRenderer || (this.movingLayers & 1 << _r.gameObject.layer) != 0 ? this.moving : this.still, _r);
                }
            }

            foreach (var _light in FindObjectsByType<Light>(FindObjectsInactive.Include))
            {
                if (_light.shadows == LightShadows.None || _light.type is not (LightType.Point or LightType.Spot))
                {
                    continue;
                }

                var _faces = new Face[_light.type == LightType.Point ? 6 : 1];

                for (var _i = 0; _i < _faces.Length; _i++)
                {
                    _faces[_i] = new Face();
                }

                this.lamps[_light] = new Lamp { Light = _light, Shadows = _light.shadows, Faces = _faces };
                _light.shadows = LightShadows.None; // URP neither culls nor draws for this light any more
            }

            foreach (var _lamp in this.lamps.Values)
            {
                _lamp.Redraw = true;
            }
        }

        /// <summary>
        /// Redraws the lamps that reach this area. Call it after a static object moved, appeared or went away, with its old and new bounds.
        /// </summary>
        public void Redraw(Bounds _Area)
        {
            foreach (var _lamp in this.lamps.Values)
            {
                if (_lamp.Light != null && _Area.SqrDistance(_lamp.Light.transform.position) < _lamp.Light.range * _lamp.Light.range)
                {
                    _lamp.Redraw = true;
                }
            }
        }

        /// <summary>
        /// Adds a moving object that was created after the last <see cref="Refresh"/>. Destroyed ones leave by themselves.
        /// </summary>
        public void AddMover(Renderer _Mover) => this.AddCaster(this.moving, _Mover);

        /// <summary>
        /// Adds every submesh that has a shadow pass.
        /// </summary>
        /// <param name="_List">The list to add to.</param>
        /// <param name="_R">The renderer.</param>
        private void AddCaster(List<Caster> _List, Renderer _R)
        {
            if (_R.shadowCastingMode == ShadowCastingMode.Off)
            {
                return;
            }

            _R.GetSharedMaterials(this.materials);

            for (var _i = 0; _i < this.materials.Count; _i++)
            {
                var _pass = this.materials[_i] == null ? -1 : this.materials[_i].FindPass("ShadowCaster");

                if (_pass >= 0)
                {
                    _List.Add(new Caster { Renderer = _R, Material = this.materials[_i], Submesh = _i, Pass = _pass });
                }
            }
        }

        /// <summary>
        /// Adds both passes to a camera.
        /// </summary>
        /// <param name="_Context">Not used.</param>
        /// <param name="_Camera">The camera that URP is about to render.</param>
        private void Enqueue(ScriptableRenderContext _Context, Camera _Camera)
        {
            var _renderer = _Camera.TryGetComponent(out UniversalAdditionalCameraData _data) ? _data.scriptableRenderer : UniversalRenderPipeline.asset.scriptableRenderer;
            _renderer.EnqueuePass(this.drawPass);
            _renderer.EnqueuePass(this.bindPass);
        }

        /// <summary>
        /// Gives the lamps in view their tiles and draws what has changed.
        /// </summary>
        /// <param name="_Cmd">Receives the commands.</param>
        /// <param name="_Lights">The lights in view.</param>
        /// <param name="_MainLight">Index of the main light.</param>
        /// <param name="_Eye">Position of the camera.</param>
        /// <param name="_ShadowDistance">The shadow distance; 0 when the camera renders no shadows.</param>
        private void Draw(CommandBuffer _Cmd, NativeArray<VisibleLight> _Lights, int _MainLight, Vector3 _Eye, float _ShadowDistance)
        {
            int _maxLights = this.constants.Length / 5, _slice = 0, _served = 0;
            Array.Fill(this.constants, noShadow, _maxLights * 4, _maxLights);
            this.visible.Clear();

            // The shader counts all visible lights except the main light.
            for (int _i = 0, _index = 0; _i < _Lights.Length && _index < _maxLights; _i++)
            {
                if (_i == _MainLight)
                {
                    continue;
                }

                var _light = _Lights[_i].light;

                if (_light != null && this.lamps.TryGetValue(_light, out var _lamp))
                {
                    var _distance = Vector3.Distance(_light.transform.position, _Eye);

                    if (_ShadowDistance > 0 && _distance - _light.range < _ShadowDistance)
                    {
                        this.visible.Add((_distance, _index, _lamp));
                    }
                }

                _index++;
            }

            this.visible.Sort(static (_A, _B) => _A.distance.CompareTo(_B.distance)); // the nearest lamps get their place first

            for (var _i = this.moving.Count - 1; _i >= 0; _i--)
            {
                var _c = this.moving[_i];

                if (_c.Renderer == null)
                {
                    this.moving[_i] = this.moving[^1];
                    this.moving.RemoveAt(this.moving.Count - 1);
                    continue;
                }

                _c.Bounds = _c.Renderer.bounds;
                this.moving[_i] = _c;
            }

            _Cmd.SetKeyword(this.punctualKeyword, true);

            for (var _i = 0; _i < this.visible.Count; _i++, _served++)
            {
                var _lamp = this.visible[_i].lamp;

                if (_slice + _lamp.Faces.Length > _maxLights || !this.FindTiles(_lamp))
                {
                    if (!this.warned)
                    {
                        Debug.LogWarning($"CachedLampShadows: room for the shadows of the nearest {_i} lamps in view, the other {this.visible.Count - _i} have none. Use a larger atlas, smaller tiles or fewer lamps with shadows.", this);
                    }

                    this.warned = true;
                    break;
                }

                var _light = _lamp.Light;

                if (_lamp.Redraw || _lamp.Range != _light.range || _lamp.Angle != _light.spotAngle || _lamp.Pose != _light.transform.localToWorldMatrix)
                {
                    this.DrawStatic(_Cmd, _lamp);
                }

                this.constants[_maxLights * 4 + this.visible[_i].index] = new Vector4(_light.shadowStrength, _lamp.Quality, _lamp.Faces.Length == 6 ? 1 : 0, _slice);

                foreach (var _face in _lamp.Faces)
                {
                    for (var _c = 0; _c < 4; _c++)
                    {
                        this.constants[_slice * 4 + _c] = _face.ToAtlas.GetColumn(_c);
                    }

                    _slice++;
                }
            }

            // D3D12 copies depth only as a whole texture. One copy still costs less than redrawing the used tiles.
            if (this.liveDirty)
            {
                _Cmd.CopyTexture(this.staticAtlas, this.liveAtlas);
            }

            this.liveDirty = false;
            _Cmd.SetRenderTarget(this.liveAtlas, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);

            for (var _i = 0; _i < _served; _i++)
            {
                foreach (var _face in this.visible[_i].lamp.Faces)
                {
                    this.DrawMoving(_Cmd, this.visible[_i].lamp, _face);
                }
            }

            _Cmd.SetGlobalDepthBias(0, 0);
            _Cmd.SetKeyword(this.punctualKeyword, false);
            _Cmd.SetBufferData(this.constantBuffer, this.constants);
            this.anyShadow = _slice > 0;
        }

        /// <summary>
        /// What URP's AdditionalLightsShadowCasterPass sets for the lit shaders.
        /// </summary>
        private void Bind(CommandBuffer _Cmd, Vector4 _Fade)
        {
            float _texel = 1f / this.atlasSize, _half = .5f * _texel;
            _Cmd.SetGlobalConstantBuffer(this.constantBuffer, constantsId, 0, this.constants.Length * 16);
            _Cmd.SetGlobalVector(atlasSizeId, new Vector4(_texel, _texel, this.atlasSize, this.atlasSize));
            _Cmd.SetGlobalVector(offset0Id, new Vector4(-_half, -_half, _half, -_half));
            _Cmd.SetGlobalVector(offset1Id, new Vector4(-_half, _half, _half, _half));
            _Cmd.SetGlobalVector(fadeId, _Fade);

            if (!this.anyShadow)
            {
                return;
            }

            _Cmd.SetKeyword(this.shadowKeyword, true);
            _Cmd.SetKeyword(this.softKeyword, true); // hard lamps have quality 0
        }

        /// <summary>
        /// Keeps the tiles of the lamp, or takes the ones that were not used for the longest time.
        /// </summary>
        private bool FindTiles(Lamp _Lamp)
        {
            foreach (var _face in _Lamp.Faces)
            {
                if (_face.Tile < 0)
                {
                    var _oldest = 0;

                    for (var _t = 1; _t < this.tileFrame.Length; _t++)
                    {
                        if (this.tileFrame[_t] < this.tileFrame[_oldest])
                        {
                            _oldest = _t;
                        }
                    }

                    if (this.tileOwner[_oldest] != null && this.tileFrame[_oldest] == Time.renderedFrameCount)
                    {
                        return false;
                    }

                    if (this.tileOwner[_oldest] != null)
                    {
                        this.tileOwner[_oldest].Tile = -1;
                    }

                    this.tileOwner[_oldest] = _face;
                    _face.Tile = _oldest;
                    _Lamp.Redraw = true;
                }

                this.tileFrame[_face.Tile] = Time.renderedFrameCount;
            }

            return true;
        }

        /// <summary>
        /// Draws the static casters of a lamp into the static atlas.
        /// </summary>
        /// <param name="_Cmd">Receives the commands.</param>
        /// <param name="_Lamp">The lamp.</param>
        private void DrawStatic(CommandBuffer _Cmd, Lamp _Lamp)
        {
            this.Measure(_Lamp);
            this.inRange.Clear();

            foreach (var _s in this.still)
            {
                var _c = _s;

                if (!CanCast(_c.Renderer))
                {
                    continue;
                }

                _c.Bounds = _c.Renderer.bounds;

                if (InRange(_Lamp, _c.Bounds))
                {
                    this.inRange.Add(_c);
                }
            }

            _Cmd.SetRenderTarget(this.staticAtlas, RenderBufferLoadAction.Load, RenderBufferStoreAction.Store);

            foreach (var _face in _Lamp.Faces)
            {
                _Cmd.SetViewport(_face.Viewport);
                _Cmd.DrawProcedural(Matrix4x4.identity, this.material, 0, MeshTopology.Triangles, 3);
                BeginCasters(_Cmd, _Lamp, _face);

                foreach (var _c in this.inRange)
                {
                    if (GeometryUtility.TestPlanesAABB(_face.Planes, _c.Bounds))
                    {
                        _Cmd.DrawRenderer(_c.Renderer, _c.Material, _c.Submesh, _c.Pass);
                    }
                }
            }

            this.liveDirty = true;
        }

        /// <summary>
        /// Draws the moving casters of a face into the live atlas.
        /// </summary>
        /// <param name="_Cmd">Receives the commands.</param>
        /// <param name="_Lamp">The lamp.</param>
        /// <param name="_Face">The face.</param>
        private void DrawMoving(CommandBuffer _Cmd, Lamp _Lamp, Face _Face)
        {
            var _began = false;

            foreach (var _c in this.moving)
            {
                if (!InRange(_Lamp, _c.Bounds) || !GeometryUtility.TestPlanesAABB(_Face.Planes, _c.Bounds) || !CanCast(_c.Renderer))
                {
                    continue;
                }

                if (!_began)
                {
                    BeginCasters(_Cmd, _Lamp, _Face);
                }

                _Cmd.DrawRenderer(_c.Renderer, _c.Material, _c.Submesh, _c.Pass);
                _began = this.liveDirty = true;
            }
        }

        /// <summary>
        /// Tells whether a lamp reaches an area.
        /// </summary>
        /// <param name="_Lamp">The lamp.</param>
        /// <param name="_Bounds">The area.</param>
        /// <returns>True if it does.</returns>
        private static bool InRange(Lamp _Lamp, Bounds _Bounds) => _Bounds.SqrDistance(_Lamp.Position) < _Lamp.Range * _Lamp.Range;

        /// <summary>
        /// Tells whether a renderer is there and switched on.
        /// </summary>
        /// <param name="_R">The renderer.</param>
        /// <returns>True if it casts a shadow now.</returns>
        private static bool CanCast(Renderer _R) => _R != null && _R.enabled && _R.gameObject.activeInHierarchy;

        /// <summary>
        /// Sets viewport, matrices and bias for a face.
        /// </summary>
        /// <param name="_Cmd">Receives the commands.</param>
        /// <param name="_Lamp">The lamp.</param>
        /// <param name="_Face">The face.</param>
        private static void BeginCasters(CommandBuffer _Cmd, Lamp _Lamp, Face _Face)
        {
            _Cmd.SetViewport(_Face.Viewport);
            _Cmd.SetViewProjectionMatrices(_Face.View, _Lamp.Projection);
            _Cmd.SetGlobalDepthBias(1, _Lamp.SlopeBias);
            _Cmd.SetGlobalVector(biasId, _Lamp.Bias);
            _Cmd.SetGlobalVector(lightPositionId, _Lamp.Position);
        }

        /// <summary>
        /// Matrices and bias as in ShadowUtils, so that the shadows look like URP's own.
        /// </summary>
        private void Measure(Lamp _Lamp)
        {
            var _light = _Lamp.Light;
            var _asset = UniversalRenderPipeline.asset;
            var _data = _light.GetUniversalAdditionalLightData();
            bool _point = _Lamp.Faces.Length == 6, _soft = _Lamp.Shadows == LightShadows.Soft;
            _Lamp.Redraw = false;
            _Lamp.Pose = _light.transform.localToWorldMatrix;
            _Lamp.Position = _light.transform.position;
            _Lamp.Range = _light.range;
            _Lamp.Angle = _light.spotAngle;
            _Lamp.Quality = !_soft ? 0 : Mathf.Max(1, (int)(_data.softShadowQuality == SoftShadowQuality.UsePipelineSettings ? this.softQuality : _data.softShadowQuality));

            // Guard band against gaps between cube faces, within 3 % of URP's table for 128 to 1024 texels.
            var _angle = _point ? 90 + (_soft ? 735f : 520f) / this.tileSize : _light.spotAngle;
            float _texel = Mathf.Tan(_angle * .5f * Mathf.Deg2Rad) * _light.range / this.tileSize, _kernel = _soft ? _Lamp.Quality + .5f : 1;
            var _depthBias = _data.usePipelineSettings ? _asset.shadowDepthBias : _light.shadowBias;
            var _normalBias = _point ? 0 : _data.usePipelineSettings ? _asset.shadowNormalBias : _light.shadowNormalBias;
#if UNITY_6000_7_OR_NEWER
            var _slopeScale = GraphicsSettings.TryGetRenderPipelineSettings<URPShadowBiasSettings>(out var _settings) && _settings.depthBiasMode == ShadowDepthBiasMode.SlopeScale;
#else
            var _slopeScale = false; // URP 17.6 has only the older bias, and for it counts a lamp without a quality of its own as Medium

            if (_soft && _data.softShadowQuality == SoftShadowQuality.UsePipelineSettings)
            {
                _kernel = 2.5f;
            }
#endif
            _Lamp.Bias = new Vector4((_slopeScale ? -.05f : -_depthBias) * _texel * _kernel, -_normalBias * _texel * _kernel, (float)_light.type, 0);
            _Lamp.SlopeBias = _slopeScale ? Mathf.Lerp(2.5f, 5 * _kernel, _depthBias) : 2.5f;

            _Lamp.Projection = Matrix4x4.Perspective(_angle, 1, _light.shadowNearPlane, _light.range);
            var _clip = _Lamp.Projection;

            if (SystemInfo.usesReversedZBuffer)
            {
                _clip.SetRow(2, -_clip.GetRow(2));
            }

            var _clipToUv = Matrix4x4.TRS(Vector3.one * .5f, Quaternion.identity, Vector3.one * .5f);
            var _row = this.atlasSize / this.tileSize;
            var _size = this.tileSize / (float)this.atlasSize;

            for (var _i = 0; _i < _Lamp.Faces.Length; _i++)
            {
                var _face = _Lamp.Faces[_i];
                var _rotation = _point ? Quaternion.LookRotation(faceDirections[_i], faceDirections[_i].y == 0 ? Vector3.up : Vector3.forward) : _light.transform.rotation;
                int _x = _face.Tile % _row, _y = _face.Tile / _row;
                _face.View = Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.TRS(_Lamp.Position, _rotation, Vector3.one).inverse;
                _face.Viewport = new Rect(_x * this.tileSize, _y * this.tileSize, this.tileSize, this.tileSize);
                _face.ToAtlas = Matrix4x4.TRS(new Vector3(_x * _size, _y * _size), Quaternion.identity, new Vector3(_size, _size, 1)) * _clipToUv * _clip * _face.View;
                GeometryUtility.CalculateFrustumPlanes(_Lamp.Projection * _face.View, _face.Planes);
            }
        }
        #endregion
    }
}
