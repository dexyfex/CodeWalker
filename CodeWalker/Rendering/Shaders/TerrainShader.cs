using Vortice.Direct3D11;
using Vortice.DXGI;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MapFlags = Vortice.Direct3D11.MapFlags;
using CodeWalker.Mathematics;
using System.Numerics;
using CodeWalker.GameFiles;
using CodeWalker.World;

namespace CodeWalker.Rendering
{

    public struct TerrainShaderVSSceneVars
    {
        public Matrix4x4 ViewProj;
    }
    public struct TerrainShaderVSEntityVars
    {
        public Vector4 CamRel;
        public Quaternion Orientation;
        public uint HasSkeleton;
        public uint HasTransforms;
        public uint TintPaletteIndex;
        public uint Pad1;
        public Vector3 Scale;
        public uint Pad2;
    }
    public struct TerrainShaderVSModelVars
    {
        public Matrix4x4 Transform;
    }
    public struct TerrainShaderVSGeomVars
    {
        public uint EnableTint;
        public float TintYVal;
        public uint Pad4;
        public uint Pad5;
    }
    public struct TerrainShaderPSSceneVars
    {
        public ShaderGlobalLightParams GlobalLights;
        public uint EnableShadows;
        public uint RenderMode; //0=default, 1=normals, 2=tangents, 3=colours, 4=texcoords, 5=diffuse, 6=normalmap, 7=spec, 8=direct
        public uint RenderModeIndex; //colour/texcoord index
        public uint RenderSamplerCoord; //which texcoord to use in single texture mode
    }
    public struct TerrainShaderPSGeomVars
    {
        public uint EnableTexture0;
        public uint EnableTexture1;
        public uint EnableTexture2;
        public uint EnableTexture3;
        public uint EnableTexture4;
        public uint EnableTextureMask;
        public uint EnableNormalMap;
        public uint ShaderName;
        public uint EnableTint;
        public uint EnableVertexColour;
        public float bumpiness;
        public uint Pad102;
    }

    public class TerrainShader : Shader, IDisposable
    {
        bool disposed = false;

        ID3D11VertexShader pncctvs;
        ID3D11VertexShader pnccttvs;
        ID3D11VertexShader pnccttxvs;
        ID3D11VertexShader pncctttxvs;
        ID3D11VertexShader pncctxvs;
        ID3D11VertexShader pnctttxvs;
        ID3D11VertexShader pncttxvs;
        ID3D11PixelShader terrainps;
        ID3D11PixelShader terrainpsdef;
        GpuVarsBuffer<TerrainShaderVSSceneVars> VSSceneVars;
        GpuVarsBuffer<TerrainShaderVSEntityVars> VSEntityVars;
        GpuVarsBuffer<TerrainShaderVSModelVars> VSModelVars;
        GpuVarsBuffer<TerrainShaderVSGeomVars> VSGeomVars;
        GpuVarsBuffer<TerrainShaderPSSceneVars> PSSceneVars;
        GpuVarsBuffer<TerrainShaderPSGeomVars> PSGeomVars;
        ID3D11SamplerState texsampler;
        ID3D11SamplerState texsampleranis;
        ID3D11SamplerState texsamplertnt;
        public bool AnisotropicFilter = false;
        public WorldRenderMode RenderMode = WorldRenderMode.Default;
        public int RenderVertexColourIndex = 1;
        public int RenderTextureCoordIndex = 1;
        public int RenderTextureSamplerCoord = 1;
        public ShaderParamNames RenderTextureSampler = ShaderParamNames.DiffuseSampler;
        public bool Deferred = false;

        private Dictionary<VertexType, ID3D11InputLayout> layouts = new Dictionary<VertexType, ID3D11InputLayout>();


        public TerrainShader(ID3D11Device device)
        {
            byte[] vspncct = PathUtil.ReadAllBytes("Shaders\\TerrainVS_PNCCT.cso");
            byte[] vspncctt = PathUtil.ReadAllBytes("Shaders\\TerrainVS_PNCCTT.cso");
            byte[] vspnccttx = PathUtil.ReadAllBytes("Shaders\\TerrainVS_PNCCTTX.cso");
            byte[] vspncctttx = PathUtil.ReadAllBytes("Shaders\\TerrainVS_PNCCTTTX.cso");
            byte[] vspncctx = PathUtil.ReadAllBytes("Shaders\\TerrainVS_PNCCTX.cso");
            byte[] vspnctttx = PathUtil.ReadAllBytes("Shaders\\TerrainVS_PNCTTTX.cso");
            byte[] vspncttx = PathUtil.ReadAllBytes("Shaders\\TerrainVS_PNCTTX.cso");
            byte[] psbytes = PathUtil.ReadAllBytes("Shaders\\TerrainPS.cso");
            byte[] psdefbytes = PathUtil.ReadAllBytes("Shaders\\TerrainPS_Deferred.cso");

            pncctvs = device.CreateVertexShader(vspncct);
            pnccttvs = device.CreateVertexShader(vspncctt);
            pnccttxvs = device.CreateVertexShader(vspnccttx);
            pncctttxvs = device.CreateVertexShader(vspncctttx);
            pncctxvs = device.CreateVertexShader(vspncctx);
            pnctttxvs = device.CreateVertexShader(vspnctttx);
            pncttxvs = device.CreateVertexShader(vspncttx);
            terrainps = device.CreatePixelShader(psbytes);
            terrainpsdef = device.CreatePixelShader(psdefbytes);

            VSSceneVars = new GpuVarsBuffer<TerrainShaderVSSceneVars>(device);
            VSEntityVars = new GpuVarsBuffer<TerrainShaderVSEntityVars>(device);
            VSModelVars = new GpuVarsBuffer<TerrainShaderVSModelVars>(device);
            VSGeomVars = new GpuVarsBuffer<TerrainShaderVSGeomVars>(device);
            PSSceneVars = new GpuVarsBuffer<TerrainShaderPSSceneVars>(device);
            PSGeomVars = new GpuVarsBuffer<TerrainShaderPSGeomVars>(device);

            //supported layouts - requires Position, Normal, Colour, Texcoord
            layouts.Add(VertexType.PNCCT, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCCT), vspncct));
            layouts.Add(VertexType.PNCCTT, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCCTT), vspncctt));
            layouts.Add(VertexType.PNCTTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCTTX), vspncttx));
            layouts.Add(VertexType.PNCTTTX_3, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCTTTX_3), vspnctttx));
            layouts.Add(VertexType.PNCCTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCCTX), vspncctx));
            layouts.Add(VertexType.PNCCTTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCCTTX), vspnccttx));
            layouts.Add(VertexType.PNCCTTX_2, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCCTTX_2), vspnccttx));
            layouts.Add(VertexType.PNCCTTTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCCTTTX), vspncctttx));



            texsampler = device.CreateSamplerState(new SamplerDescription()
            {
                AddressU = TextureAddressMode.Wrap,
                AddressV = TextureAddressMode.Wrap,
                AddressW = TextureAddressMode.Wrap,
                BorderColor = Color.Black.ToVortice(),
                ComparisonFunc = ComparisonFunction.Always,
                Filter = Filter.MinMagMipLinear,
                MaxAnisotropy = 1,
                MaxLOD = float.MaxValue,
                MinLOD = 0,
                MipLODBias = 0,
            });
            texsampleranis = device.CreateSamplerState(new SamplerDescription()
            {
                AddressU = TextureAddressMode.Wrap,
                AddressV = TextureAddressMode.Wrap,
                AddressW = TextureAddressMode.Wrap,
                BorderColor = Color.Black.ToVortice(),
                ComparisonFunc = ComparisonFunction.Always,
                Filter = Filter.Anisotropic,
                MaxAnisotropy = 8,
                MaxLOD = float.MaxValue,
                MinLOD = 0,
                MipLODBias = 0,
            });
            texsamplertnt = device.CreateSamplerState(new SamplerDescription()
            {
                AddressU = TextureAddressMode.Wrap,
                AddressV = TextureAddressMode.Wrap,
                AddressW = TextureAddressMode.Wrap,
                BorderColor = Color.White.ToVortice(),
                ComparisonFunc = ComparisonFunction.Always,
                Filter = Filter.MinMagMipPoint,
                MaxAnisotropy = 1,
                MaxLOD = float.MaxValue,
                MinLOD = 0,
                MipLODBias = 0,
            });

        }


        private void SetVertexShader(ID3D11DeviceContext context, uint shaderhash)
        {
            //no longer used.


            //PNCCT     terrain_cb_w_4lyr_lod (terrain_cb_w_4lyr_lod.sps)
            //PNCCTT    terrain_cb_w_4lyr_2tex_blend_lod (terrain_cb_w_4lyr_2tex_blend_lod.sps)
            //PNCTTX    terrain_cb_w_4lyr_cm (terrain_cb_w_4lyr_cm.sps)
            //PNCTTX    terrain_cb_w_4lyr_cm_tnt (terrain_cb_w_4lyr_cm_tnt.sps)
            //PNCTTTX_3 terrain_cb_w_4lyr_cm_pxm (terrain_cb_w_4lyr_cm_pxm.sps)
            //PNCTTTX_3 terrain_cb_w_4lyr_cm_pxm_tnt (terrain_cb_w_4lyr_cm_pxm_tnt.sps)
            //PNCCTX    terrain_cb_w_4lyr (terrain_cb_w_4lyr.sps)
            //PNCCTX    terrain_cb_w_4lyr_spec (terrain_cb_w_4lyr_spec.sps)
            //PNCCTTX   terrain_cb_w_4lyr_2tex (terrain_cb_w_4lyr_2tex.sps)
            //PNCCTTX   terrain_cb_w_4lyr_2tex_blend (terrain_cb_w_4lyr_2tex_blend.sps)
            //PNCCTTX_2 terrain_cb_w_4lyr_pxm (terrain_cb_w_4lyr_pxm.sps)
            //PNCCTTX_2 terrain_cb_w_4lyr_pxm_spm (terrain_cb_w_4lyr_pxm_spm.sps)
            //PNCCTTX_2 terrain_cb_w_4lyr_spec_pxm (terrain_cb_w_4lyr_spec_pxm.sps)
            //PNCCTTTX  terrain_cb_w_4lyr_2tex_pxm (terrain_cb_w_4lyr_2tex_pxm.sps)
            //PNCCTTTX  terrain_cb_w_4lyr_2tex_blend_pxm (terrain_cb_w_4lyr_2tex_blend_pxm.sps)
            //PNCCTTTX  terrain_cb_w_4lyr_2tex_blend_pxm_spm (terrain_cb_w_4lyr_2tex_blend_pxm_spm.sps)


            VertexType vt = VertexType.Default;
            switch (shaderhash)
            {
                case 295525123: //terrain_cb_w_4lyr_cm (terrain_cb_w_4lyr_cm.sps)  vt: PNCTTX
                case 417637541: //terrain_cb_w_4lyr_cm_tnt (terrain_cb_w_4lyr_cm_tnt.sps)  vt: PNCTTX
                    vt = VertexType.PNCTTX;
                    break;
                case 3965214311: //terrain_cb_w_4lyr_cm_pxm_tnt (terrain_cb_w_4lyr_cm_pxm_tnt.sps)  vt: PNCTTTX_3
                case 4186046662: //terrain_cb_w_4lyr_cm_pxm (terrain_cb_w_4lyr_cm_pxm.sps)  vt: PNCTTTX_3
                    vt = VertexType.PNCTTTX; //cs6_08_struct08
                    break;
                case 3051127652: //terrain_cb_w_4lyr (terrain_cb_w_4lyr.sps)  vt: PNCCTX
                case 646532852: //terrain_cb_w_4lyr_spec (terrain_cb_w_4lyr_spec.sps)  vt: PNCCTX
                    vt = VertexType.PNCCTX; //hw1_07_grnd_c..
                    break;
                case 2535953532: //terrain_cb_w_4lyr_2tex_blend_lod (terrain_cb_w_4lyr_2tex_blend_lod.sps)  vt: PNCCTT
                    vt = VertexType.PNCCTT; //cs1_12_riverbed1_lod..
                    break;
                case 137526804: //terrain_cb_w_4lyr_lod (terrain_cb_w_4lyr_lod.sps)  vt: PNCCT
                    vt = VertexType.PNCCT; //brdgeplatform_01_lod..
                    break;
                case 2316006813: //terrain_cb_w_4lyr_2tex_blend (terrain_cb_w_4lyr_2tex_blend.sps)  vt: PNCCTTX
                case 3112820305: //terrain_cb_w_4lyr_2tex (terrain_cb_w_4lyr_2tex.sps)  vt: PNCCTTX
                case 2601000386: //terrain_cb_w_4lyr_spec_pxm (terrain_cb_w_4lyr_spec_pxm.sps)  vt: PNCCTTX_2
                case 4105814572: //terrain_cb_w_4lyr_pxm (terrain_cb_w_4lyr_pxm.sps)  vt: PNCCTTX_2
                case 3400824277: //terrain_cb_w_4lyr_pxm_spm (terrain_cb_w_4lyr_pxm_spm.sps)  vt: PNCCTTX_2
                    vt = VertexType.PNCCTTX; //ch2_04_land02b, ch2_06_terrain01a .. vb_35_beacha
                    break;
                case 653544224: //terrain_cb_w_4lyr_2tex_blend_pxm_spm (terrain_cb_w_4lyr_2tex_blend_pxm_spm.sps)  vt: PNCCTTTX
                case 2486206885: //terrain_cb_w_4lyr_2tex_blend_pxm (terrain_cb_w_4lyr_2tex_blend_pxm.sps)  vt: PNCCTTTX
                case 1888432890: //terrain_cb_w_4lyr_2tex_pxm (terrain_cb_w_4lyr_2tex_pxm.sps)  vt: PNCCTTTX
                    vt = VertexType.PNCCTTTX; //ch1_04b_vineland01..
                    break;
                default:
                    break;
            }
            SetVertexShader(context, vt);
        }
        private void SetVertexShader(ID3D11DeviceContext context, VertexType type)
        {
            ID3D11VertexShader vs = pnccttxvs;
            switch (type)
            {
                case VertexType.PNCCT: vs = pncctvs; break;
                case VertexType.PNCCTT: vs = pnccttvs; break;
                case VertexType.PNCTTX: vs = pncttxvs; break;
                case VertexType.PNCTTTX_3: vs = pnctttxvs; break;
                case VertexType.PNCCTX: vs = pncctxvs; break;
                case VertexType.PNCCTTX: vs = pnccttxvs; break;
                case VertexType.PNCCTTX_2: vs = pnccttxvs; break;
                case VertexType.PNCCTTTX: vs = pncctttxvs; break;
            }
            context.VSSetShader(vs);
        }

        public override void SetShader(ID3D11DeviceContext context)
        {
            context.PSSetShader(Deferred ? terrainpsdef : terrainps);
        }

        public override bool SetInputLayout(ID3D11DeviceContext context, VertexType type)
        {
            ID3D11InputLayout l;
            if (layouts.TryGetValue(type, out l))
            {
                SetVertexShader(context, type); //need to use the correct VS.
                context.IASetInputLayout(l);
                return true;
            }
            return false;
        }

        public override void SetSceneVars(ID3D11DeviceContext context, Camera camera, Shadowmap shadowmap, ShaderGlobalLights lights)
        {
            uint rendermode = 0;
            uint rendermodeind = 1;

            switch (RenderMode)
            {
                case WorldRenderMode.VertexNormals:
                    rendermode = 1;
                    break;
                case WorldRenderMode.VertexTangents:
                    rendermode = 2;
                    break;
                case WorldRenderMode.VertexColour:
                    rendermode = 3;
                    rendermodeind = (uint)RenderVertexColourIndex;
                    break;
                case WorldRenderMode.TextureCoord:
                    rendermode = 4;
                    rendermodeind = (uint)RenderTextureCoordIndex;
                    break;
                case WorldRenderMode.SingleTexture:
                    switch (RenderTextureSampler)
                    {
                        case ShaderParamNames.DiffuseSampler:
                            rendermode = 5;
                            break;
                        case ShaderParamNames.BumpSampler:
                            rendermode = 6;
                            break;
                        case ShaderParamNames.SpecSampler:
                            rendermode = 7;
                            break;
                        default:
                            rendermode = 8;
                            break;
                    }
                    break;
            }


            VSSceneVars.Vars.ViewProj = Matrix4x4.Transpose(camera.ViewProjMatrix);
            VSSceneVars.Update(context);
            VSSceneVars.SetVSCBuffer(context, 0);


            PSSceneVars.Vars.GlobalLights = lights.Params;
            PSSceneVars.Vars.EnableShadows = (shadowmap != null) ? 1u : 0u;
            PSSceneVars.Vars.RenderMode = rendermode;
            PSSceneVars.Vars.RenderModeIndex = rendermodeind;
            PSSceneVars.Vars.RenderSamplerCoord = (uint)RenderTextureSamplerCoord;
            PSSceneVars.Update(context);
            PSSceneVars.SetPSCBuffer(context, 0);

            if (shadowmap != null)
            {
                shadowmap.SetFinalRenderResources(context);
            }
        }

        public override void SetEntityVars(ID3D11DeviceContext context, ref RenderableInst rend)
        {
            VSEntityVars.Vars.CamRel = new Vector4(rend.CamRel, 0.0f);
            VSEntityVars.Vars.Orientation = rend.Orientation;
            VSEntityVars.Vars.Scale = rend.Scale;
            VSEntityVars.Vars.HasSkeleton = rend.Renderable.HasSkeleton ? 1u : 0;
            VSEntityVars.Vars.HasTransforms = rend.Renderable.HasTransforms ? 1u : 0;
            VSEntityVars.Vars.TintPaletteIndex = rend.TintPaletteIndex;
            VSEntityVars.Update(context);
            VSEntityVars.SetVSCBuffer(context, 2);
        }

        public override void SetModelVars(ID3D11DeviceContext context, RenderableModel model)
        {
            if (!model.UseTransform) return;
            VSModelVars.Vars.Transform = Matrix4x4.Transpose(model.Transform);
            VSModelVars.Update(context);
            VSModelVars.SetVSCBuffer(context, 3);
        }

        public override void SetGeomVars(ID3D11DeviceContext context, RenderableGeometry geom)
        {
            RenderableTexture texture0 = null;
            RenderableTexture texture1 = null;
            RenderableTexture texture2 = null;
            RenderableTexture texture3 = null;
            RenderableTexture texture4 = null;
            RenderableTexture texturemask = null;
            RenderableTexture tintpal = null;
            RenderableTexture normals0 = null;
            RenderableTexture normals1 = null;
            RenderableTexture normals2 = null;
            RenderableTexture normals3 = null;
            RenderableTexture normals4 = null;
            float tntpalind = 0.0f;
            bool usevc = true;

            if ((geom.RenderableTextures != null) && (geom.RenderableTextures.Length > 0))
            {
                for (int i = 0; i < geom.RenderableTextures.Length; i++)
                {
                    var itex = geom.RenderableTextures[i];
                    if (geom.HDTextureEnable)
                    {
                        var hdtex = geom.RenderableTexturesHD[i];
                        if ((hdtex != null) && (hdtex.IsLoaded))
                        {
                            itex = hdtex;
                        }
                    }
                    var ihash = geom.TextureParamHashes[i];
                    switch (ihash)
                    {
                        case ShaderParamNames.DiffuseSampler:
                            texture0 = itex;
                            break;
                        case ShaderParamNames.TextureSampler_layer0:
                            texture1 = itex;
                            break;
                        case ShaderParamNames.TextureSampler_layer1:
                            texture2 = itex;
                            break;
                        case ShaderParamNames.TextureSampler_layer2:
                            texture3 = itex;
                            break;
                        case ShaderParamNames.TextureSampler_layer3:
                            texture4 = itex;
                            break;
                        case ShaderParamNames.BumpSampler:
                            normals0 = itex;
                            break;
                        case ShaderParamNames.BumpSampler_layer0:
                            normals1 = itex;
                            break;
                        case ShaderParamNames.BumpSampler_layer1:
                            normals2 = itex;
                            break;
                        case ShaderParamNames.BumpSampler_layer2:
                            normals3 = itex;
                            break;
                        case ShaderParamNames.BumpSampler_layer3:
                            normals4 = itex;
                            break;
                        case ShaderParamNames.lookupSampler:
                            texturemask = itex;
                            break;
                        case ShaderParamNames.TintPaletteSampler:
                            tintpal = itex;
                            if (tintpal.Key != null)
                            {
                                //this is slightly dodgy but vsentvarsdata should have the correct value in it...
                                tntpalind = (VSEntityVars.Vars.TintPaletteIndex + 0.5f) / tintpal.Key.Height;
                            }
                            break;
                    }
                }

                //if ((geom.DiffuseSampler >= 0) && (geom.DiffuseSampler < geom.Textures.Length))
                //{
                //    texture0 = geom.Textures[geom.DiffuseSampler];
                //}
                //if ((geom.TextureSampler_layer0 >= 0) && (geom.TextureSampler_layer0 < geom.Textures.Length))
                //{
                //    texture1 = geom.Textures[geom.TextureSampler_layer0];
                //}
                //if ((geom.TextureSampler_layer1 >= 0) && (geom.TextureSampler_layer1 < geom.Textures.Length))
                //{
                //    texture2 = geom.Textures[geom.TextureSampler_layer1];
                //}
                //if ((geom.TextureSampler_layer2 >= 0) && (geom.TextureSampler_layer2 < geom.Textures.Length))
                //{
                //    texture3 = geom.Textures[geom.TextureSampler_layer2];
                //}
                //if ((geom.TextureSampler_layer3 >= 0) && (geom.TextureSampler_layer3 < geom.Textures.Length))
                //{
                //    texture4 = geom.Textures[geom.TextureSampler_layer3];
                //}
                //if ((geom.BumpSampler >= 0) && (geom.BumpSampler < geom.Textures.Length))
                //{
                //    normals0 = geom.Textures[geom.BumpSampler];
                //}
                //if ((geom.BumpSampler_layer0 >= 0) && (geom.BumpSampler_layer0 < geom.Textures.Length))
                //{
                //    normals1 = geom.Textures[geom.BumpSampler_layer0];
                //}
                //if ((geom.BumpSampler_layer1 >= 0) && (geom.BumpSampler_layer1 < geom.Textures.Length))
                //{
                //    normals2 = geom.Textures[geom.BumpSampler_layer1];
                //}
                //if ((geom.BumpSampler_layer2 >= 0) && (geom.BumpSampler_layer2 < geom.Textures.Length))
                //{
                //    normals3 = geom.Textures[geom.BumpSampler_layer2];
                //}
                //if ((geom.BumpSampler_layer3 >= 0) && (geom.BumpSampler_layer3 < geom.Textures.Length))
                //{
                //    normals4 = geom.Textures[geom.BumpSampler_layer3];
                //}
                //if ((geom.lookupSampler >= 0) && (geom.lookupSampler < geom.Textures.Length))
                //{
                //    texturemask = geom.Textures[geom.lookupSampler];
                //}
                //if ((geom.TintPaletteSampler >= 0) && (geom.TintPaletteSampler < geom.Textures.Length))
                //{
                //    tintpal = geom.Textures[geom.TintPaletteSampler];
                //    if (tintpal.Texture != null)
                //    {
                //        //this is slightly dodgy but vsentvarsdata should have the correct value in it...
                //        tntpalind = (vsentvarsdata.TintPaletteIndex + 0.5f) / tintpal.Texture.Height;
                //    }
                //}



            }

            if (RenderMode == WorldRenderMode.SingleTexture)
            {
                usevc = false;
                switch (RenderTextureSampler)
                {
                    case ShaderParamNames.DiffuseSampler:
                    case ShaderParamNames.BumpSampler:
                    case ShaderParamNames.SpecSampler:
                        break;
                    default:
                        for (int i = 0; i < geom.RenderableTextures.Length; i++)
                        {
                            var itex = geom.RenderableTextures[i];
                            var ihash = geom.TextureParamHashes[i];
                            if (ihash == RenderTextureSampler)
                            {
                                texture0 = itex;
                                break;
                            }
                        }

                        //int directtexind = geom.GetTextureSamplerIndex(RenderTextureSampler);
                        //if ((directtexind >= 0) && (directtexind < geom.Textures.Length))
                        //{
                        //    texture0 = geom.Textures[directtexind];
                        //}
                        break;
                }
            }

            bool usediff0 = ((texture0 != null) && (texture0.ShaderResourceView != null));
            bool usediff1 = ((texture1 != null) && (texture1.ShaderResourceView != null));
            bool usediff2 = ((texture2 != null) && (texture2.ShaderResourceView != null));
            bool usediff3 = ((texture3 != null) && (texture3.ShaderResourceView != null));
            bool usediff4 = ((texture4 != null) && (texture4.ShaderResourceView != null));
            bool usemask = ((texturemask != null) && (texturemask.ShaderResourceView != null));
            bool usetint = ((tintpal != null) && (tintpal.ShaderResourceView != null));
            bool usenm = (((normals0 != null) && (normals0.ShaderResourceView != null)) || ((normals1 != null) && (normals1.ShaderResourceView != null)));


            float bumpiness = 1.0f;
            if (usenm)
            {
                bumpiness = geom.bumpiness;
            }


            PSGeomVars.Vars.EnableTexture0 = usediff0 ? 1u : 0u;
            PSGeomVars.Vars.EnableTexture1 = usediff1 ? 1u : 0u;
            PSGeomVars.Vars.EnableTexture2 = usediff2 ? 1u : 0u;
            PSGeomVars.Vars.EnableTexture3 = usediff3 ? 1u : 0u;
            PSGeomVars.Vars.EnableTexture4 = usediff4 ? 1u : 0u;
            PSGeomVars.Vars.EnableTextureMask = usemask ? 1u : 0u;
            PSGeomVars.Vars.EnableNormalMap = usenm ? 1u : 0u;
            PSGeomVars.Vars.ShaderName = geom.DrawableGeom.Shader.Name.Hash;
            PSGeomVars.Vars.EnableTint = usetint ? 1u : 0u;
            PSGeomVars.Vars.EnableVertexColour = usevc ? 1u : 0u;
            PSGeomVars.Vars.bumpiness = bumpiness;//
            PSGeomVars.Update(context);
            PSGeomVars.SetPSCBuffer(context, 2);

            VSGeomVars.Vars.EnableTint = usetint ? 1u : 0u;
            VSGeomVars.Vars.TintYVal = tntpalind;
            VSGeomVars.Update(context);
            VSGeomVars.SetVSCBuffer(context, 4);


            context.VSSetSampler(0, texsamplertnt);
            context.PSSetSampler(0, AnisotropicFilter ? texsampleranis : texsampler);

            if (usediff0) texture0.SetPSResource(context, 0);
            if (usediff1) texture1.SetPSResource(context, 2);
            if (usediff2) texture2.SetPSResource(context, 3);
            if (usediff3) texture3.SetPSResource(context, 4);
            if (usediff4) texture4.SetPSResource(context, 5);
            if (usemask) texturemask.SetPSResource(context, 6);
            if (usetint) tintpal.SetVSResource(context, 0);
            if (normals0 != null) normals0.SetPSResource(context, 7);
            if (normals1 != null) normals1.SetPSResource(context, 8);
            if (normals2 != null) normals2.SetPSResource(context, 9);
            if (normals3 != null) normals3.SetPSResource(context, 10);
            if (normals4 != null) normals4.SetPSResource(context, 11);

        }

        public override void UnbindResources(ID3D11DeviceContext context)
        {
            context.VSSetConstantBuffer(0, null);
            context.PSSetConstantBuffer(0, null);
            context.VSSetConstantBuffer(1, null); //shadowmap
            context.PSSetConstantBuffer(1, null); //shadowmap
            context.PSSetShaderResource(1, null);//shadowmap
            context.PSSetSampler(1, null); //shadowmap
            context.VSSetConstantBuffer(2, null);
            context.VSSetConstantBuffer(3, null);
            context.PSSetConstantBuffer(2, null);
            context.VSSetConstantBuffer(4, null);
            context.VSSetSampler(0, null);
            context.PSSetSampler(0, null);
            context.VSSetShaderResource(0, null);
            context.PSSetShaderResource(0, null);
            context.PSSetShaderResource(2, null);
            context.PSSetShaderResource(3, null);
            context.PSSetShaderResource(4, null);
            context.PSSetShaderResource(5, null);
            context.PSSetShaderResource(6, null);
            context.PSSetShaderResource(7, null);
            context.PSSetShaderResource(8, null);
            context.PSSetShaderResource(9, null);
            context.PSSetShaderResource(10, null);
            context.PSSetShaderResource(11, null);
            context.VSSetShader(null);
            context.PSSetShader(null);
        }


        public void Dispose()
        {
            if (disposed) return;

            if (texsampler != null)
            {
                texsampler.Dispose();
                texsampler = null;
            }
            if (texsampleranis != null)
            {
                texsampleranis.Dispose();
                texsampleranis = null;
            }
            if (texsamplertnt != null)
            {
                texsamplertnt.Dispose();
                texsamplertnt = null;
            }

            foreach (ID3D11InputLayout layout in layouts.Values)
            {
                layout.Dispose();
            }
            layouts.Clear();

            VSSceneVars.Dispose();
            VSEntityVars.Dispose();
            VSModelVars.Dispose();
            VSGeomVars.Dispose();
            PSSceneVars.Dispose();
            PSGeomVars.Dispose();

            terrainps.Dispose();
            terrainpsdef.Dispose();
            pncctvs.Dispose();
            pnccttvs.Dispose();
            pnccttxvs.Dispose();
            pncctttxvs.Dispose();
            pncctxvs.Dispose();
            pnctttxvs.Dispose();
            pncttxvs.Dispose();

            disposed = true;
        }
    }
}
