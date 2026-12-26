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

    public struct ShadowShaderVSSceneVars
    {
        public Matrix4x4 ViewProj;
        public Vector4 WindVector;
    }
    public struct ShadowShaderVSEntityVars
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
    public struct ShadowShaderVSModelVars
    {
        public Matrix4x4 Transform;
    }
    //public struct ShadowShaderVSGeomVars
    //{
    //    public uint EnableTint;
    //    public float TintYVal;
    //    public uint IsDecal;
    //    public uint Pad5;
    //}
    public struct ShadowShaderGeomVars
    {
        public uint EnableTexture;
        public uint EnableTint;
        public uint IsDecal;
        public uint EnableWind;
        public Vector4 WindOverrideParams;
    }

    public class ShadowShader : Shader, IDisposable
    {
        bool disposed = false;

        ID3D11VertexShader shadowvs;
        ID3D11VertexShader shadowvs_skin;
        ID3D11PixelShader shadowps;

        GpuVarsBuffer<ShadowShaderVSSceneVars> VSSceneVars;
        GpuVarsBuffer<ShadowShaderVSEntityVars> VSEntityVars;
        GpuVarsBuffer<ShadowShaderVSModelVars> VSModelVars;
        GpuVarsBuffer<ShadowShaderGeomVars> GeomVars;
        GpuABuffer<Matrix3_s> BoneMatrices;
        GpuABuffer<Vector4> ClothVertices;

        ID3D11SamplerState texsampler;
        ID3D11SamplerState texsamplerc;
        //public bool DecalMode = false;

        public Vector4 WindVector { get; set; }

        Matrix3_s[] defaultBoneMatrices;
        bool defaultBoneMatricesBound = false;


        private Dictionary<VertexType, ID3D11InputLayout> layouts = new Dictionary<VertexType, ID3D11InputLayout>();

        public ShadowShader(ID3D11Device device)
        {
            byte[] vsbytes = PathUtil.ReadAllBytes("Shaders\\ShadowVS.cso");
            byte[] vssbytes = PathUtil.ReadAllBytes("Shaders\\ShadowVS_Skin.cso");
            byte[] psbytes = PathUtil.ReadAllBytes("Shaders\\ShadowPS.cso");

            shadowvs = device.CreateVertexShader(vsbytes);
            shadowvs_skin = device.CreateVertexShader(vssbytes);
            shadowps = device.CreatePixelShader(psbytes);


            VSSceneVars = new GpuVarsBuffer<ShadowShaderVSSceneVars>(device);
            VSEntityVars = new GpuVarsBuffer<ShadowShaderVSEntityVars>(device);
            VSModelVars = new GpuVarsBuffer<ShadowShaderVSModelVars>(device);
            GeomVars = new GpuVarsBuffer<ShadowShaderGeomVars>(device);
            BoneMatrices = new GpuABuffer<Matrix3_s>(device, 255);
            ClothVertices = new GpuABuffer<Vector4>(device, 254);


            //supported layouts - requires Position, Normal, Colour, Texcoord
            layouts.Add(VertexType.Default, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.Default), vsbytes));
            layouts.Add(VertexType.DefaultEx, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.DefaultEx), vsbytes));
            layouts.Add(VertexType.PNCCT, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCCT), vsbytes));
            layouts.Add(VertexType.PNCCTTTT, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCCTTTT), vsbytes));
            layouts.Add(VertexType.PNCTTTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCTTTX), vsbytes));
            layouts.Add(VertexType.PNCTTTX_2, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCTTTX_2), vsbytes));
            layouts.Add(VertexType.PNCTTTX_3, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCTTTX_3), vsbytes));
            layouts.Add(VertexType.PNCTTTTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCTTTTX), vsbytes));
            layouts.Add(VertexType.PNCTTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCTTX), vsbytes));
            layouts.Add(VertexType.PNCCTTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCCTTX), vsbytes));
            layouts.Add(VertexType.PNCCTTX_2, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCCTTX_2), vsbytes));
            layouts.Add(VertexType.PNCCTTTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCCTTTX), vsbytes));
            layouts.Add(VertexType.PNCCTT, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCCTT), vsbytes));
            layouts.Add(VertexType.PNCCTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCCTX), vsbytes));
            layouts.Add(VertexType.PNCH2, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCH2, VertexDeclarationTypes.GTAV3), vsbytes));
            layouts.Add(VertexType.PCCH2H4, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PCCH2H4, VertexDeclarationTypes.GTAV2), vsbytes));
            layouts.Add(VertexType.PNCTT, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCTT), vsbytes));
            layouts.Add(VertexType.PNCTTT, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PNCTTT), vsbytes));

            layouts.Add(VertexType.PBBNCT, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PBBNCT), vssbytes));
            layouts.Add(VertexType.PBBNCTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PBBNCTX), vssbytes));
            layouts.Add(VertexType.PBBNCTT, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PBBNCTT), vssbytes));
            layouts.Add(VertexType.PBBNCTTT, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PBBNCTTT), vssbytes));
            layouts.Add(VertexType.PBBNCCT, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PBBNCCT), vssbytes));
            layouts.Add(VertexType.PBBNCCTT, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PBBNCCTT), vssbytes));//TODO
            layouts.Add(VertexType.PBBNCCTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PBBNCCTX), vssbytes));
            layouts.Add(VertexType.PBBNCTTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PBBNCTTX), vssbytes));
            layouts.Add(VertexType.PBBNCTTTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PBBNCTTTX), vssbytes));//TODO
            layouts.Add(VertexType.PBBNCCTTX, device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PBBNCCTTX), vssbytes));//TODO
            //PBBCCT todo
            //PBBNC todo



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
            texsamplerc = device.CreateSamplerState(new SamplerDescription()
            {
                AddressU = TextureAddressMode.Clamp,
                AddressV = TextureAddressMode.Clamp,
                AddressW = TextureAddressMode.Clamp,
                BorderColor = Color.Black.ToVortice(),
                ComparisonFunc = ComparisonFunction.Always,
                Filter = Filter.MinMagMipPoint,
                MaxAnisotropy = 1,
                MaxLOD = float.MaxValue,
                MinLOD = 0,
                MipLODBias = 0,
            });



            defaultBoneMatrices = new Matrix3_s[255];
            for (int i = 0; i < 255; i++)
            {
                defaultBoneMatrices[i].Row1 = Vector4.UnitX;
                defaultBoneMatrices[i].Row2 = Vector4.UnitY;
                defaultBoneMatrices[i].Row3 = Vector4.UnitZ;
            }

        }



        public override void SetShader(ID3D11DeviceContext context)
        {
            context.PSSetShader(shadowps);
        }

        public override bool SetInputLayout(ID3D11DeviceContext context, VertexType type)
        {
            ID3D11InputLayout l;
            if (layouts.TryGetValue(type, out l))
            {
                ID3D11VertexShader vs = shadowvs;
                switch (type)
                {
                    case VertexType.PBBNCT:
                    case VertexType.PBBNCTX:
                    case VertexType.PBBNCTT:
                    case VertexType.PBBNCTTT:
                    case VertexType.PBBNCCT:
                    case VertexType.PBBNCCTT:
                    case VertexType.PBBNCCTX:
                    case VertexType.PBBNCTTX:
                    case VertexType.PBBNCTTTX:
                    case VertexType.PBBNCCTTX:
                        vs = shadowvs_skin;
                        break;
                }

                context.VSSetShader(vs);


                context.IASetInputLayout(l);
                return true;
            }
            return false;
        }

        public override void SetSceneVars(ID3D11DeviceContext context, Camera camera, Shadowmap shadowmap, ShaderGlobalLights lights)
        {
        }
        public void SetSceneVars(ID3D11DeviceContext context, Matrix4x4 shadowviewproj)
        {
            VSSceneVars.Vars.ViewProj = Matrix4x4.Transpose(shadowviewproj);
            VSSceneVars.Vars.WindVector = WindVector;
            VSSceneVars.Update(context);
            VSSceneVars.SetVSCBuffer(context, 0);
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
            VSEntityVars.SetVSCBuffer(context, 1);
        }

        public override void SetModelVars(ID3D11DeviceContext context, RenderableModel model)
        {
            if ((model.Owner.Skeleton?.BoneTransforms != null) && (model.Owner.Skeleton.BoneTransforms.Length > 0))
            {
                SetBoneMatrices(context, model.Owner.Skeleton.BoneTransforms);
                defaultBoneMatricesBound = false;
            }
            else if (!defaultBoneMatricesBound)
            {
                SetBoneMatrices(context, defaultBoneMatrices);
                defaultBoneMatricesBound = true;
            }
            if (model.Owner.Cloth?.Vertices != null)
            {
                SetClothVertices(context, model.Owner.Cloth.Vertices);
            }

            if (!model.UseTransform) return;
            VSModelVars.Vars.Transform = Matrix4x4.Transpose(model.Transform);
            VSModelVars.Update(context);
            VSModelVars.SetVSCBuffer(context, 2);
        }

        public override void SetGeomVars(ID3D11DeviceContext context, RenderableGeometry geom)
        {
            RenderableTexture texture = null; // ((geom.Textures != null) && (geom.Textures.Length > 0)) ? geom.Textures[0] : null;
            //RenderableTexture tintpal = null;

            //float tntpalind = 0.0f;

            if ((geom.RenderableTextures != null) && (geom.RenderableTextures.Length > 0))
            {
                for (int i = 0; i < geom.RenderableTextures.Length; i++)
                {
                    var itex = geom.RenderableTextures[i];
                    var ihash = geom.TextureParamHashes[i];
                    switch (ihash)
                    {
                        case ShaderParamNames.DiffuseSampler:
                        case ShaderParamNames.TextureSampler_layer0:
                        case ShaderParamNames.TextureSampler_layer1:
                        case ShaderParamNames.TextureSampler_layer2:
                        case ShaderParamNames.TextureSampler_layer3:
                            texture = itex;
                            break;
                    }
                    if (texture != null) break;
                }

                ////try get default diffuse texture
                //if ((geom.DiffuseSampler >= 0) && (geom.DiffuseSampler < geom.Textures.Length))
                //{
                //    texture = geom.Textures[geom.DiffuseSampler];
                //}
                //if ((texture == null) && (geom.TextureSampler_layer0 >= 0) && (geom.TextureSampler_layer0 < geom.Textures.Length))
                //{
                //    texture = geom.Textures[geom.TextureSampler_layer0];
                //}
                //if ((texture == null) && (geom.TextureSampler_layer1 >= 0) && (geom.TextureSampler_layer1 < geom.Textures.Length))
                //{
                //    texture = geom.Textures[geom.TextureSampler_layer1];
                //}
                //if ((texture == null) && (geom.TextureSampler_layer2 >= 0) && (geom.TextureSampler_layer2 < geom.Textures.Length))
                //{
                //    texture = geom.Textures[geom.TextureSampler_layer2];
                //}
                //if ((texture == null) && (geom.TextureSampler_layer3 >= 0) && (geom.TextureSampler_layer3 < geom.Textures.Length))
                //{
                //    texture = geom.Textures[geom.TextureSampler_layer3];
                //}

                //fallback try get first texture... eventaully remove this! (helps with water for now)
                int index = 0;
                while (((texture == null)) && (index < geom.RenderableTextures.Length))
                {
                    texture = geom.RenderableTextures[index];
                    index++;
                }


                //if ((geom.PaletteTexture >= 0) && (geom.PaletteTexture < geom.Textures.Length))
                //{
                //    tintpal = geom.Textures[geom.PaletteTexture];
                //    if (tintpal.Texture != null)
                //    {
                //        //this is slightly dodgy but vsentvarsdata should have the correct value in it...
                //        tntpalind = (vsentvarsdata.TintPaletteIndex + 0.5f) / tintpal.Texture.Height;
                //    }
                //}
            }


            bool usediff = ((texture != null) && (texture.ShaderResourceView != null));


            uint windflag = 0;
            uint tintflag = 0;
            var shaderFile = geom.DrawableGeom.Shader.FileName;
            switch (shaderFile.Hash)
            {
                case 2245870123: //trees_normal_diffspec_tnt.sps
                case 3334613197: //trees_tnt.sps
                case 1229591973://{trees_normal_spec_tnt.sps}
                case 2322653400://{trees.sps}
                case 3192134330://{trees_normal.sps}
                case 1224713457://{trees_normal_spec.sps}
                case 4265705004://{trees_normal_diffspec.sps}
                    windflag = 1;
                    break;
                case 231364109: //weapon_normal_spec_cutout_palette.sps
                case 3294641629://weapon_normal_spec_detail_palette.sps
                case 731050667: //weapon_normal_spec_palette.sps
                    tintflag = 2; //use diffuse sampler alpha for tint lookup! (ignore texture alpha in PS)
                    break;
            }




            GeomVars.Vars.EnableTexture = usediff ? 1u : 0u;
            GeomVars.Vars.EnableTint = tintflag;// usetint ? 1u : 0u;
            GeomVars.Vars.IsDecal = 0u;// DecalMode ? 1u : 0u;
            GeomVars.Vars.EnableWind = windflag;
            GeomVars.Vars.WindOverrideParams = geom.WindOverrideParams;
            GeomVars.Update(context);
            GeomVars.SetPSCBuffer(context, 0);
            GeomVars.SetVSCBuffer(context, 3);

            context.VSSetSampler(0, texsamplerc);
            context.PSSetSampler(0, texsampler);
            //context.PSSetSampler(1, texsamplerc);
            if (usediff)
            {
                texture.SetPSResource(context, 0);
            }


            if (geom.BoneTransforms != null)
            {
                SetBoneMatrices(context, geom.BoneTransforms);
                defaultBoneMatricesBound = false;
            }

        }

        public void SetBoneMatrices(ID3D11DeviceContext context, Matrix3_s[] matrices)
        {
            BoneMatrices.Update(context, matrices);
            BoneMatrices.SetVSCBuffer(context, 7);
        }

        public void SetClothVertices(ID3D11DeviceContext context, Vector4[] vertices)
        {
            ClothVertices.Update(context, vertices);
            ClothVertices.SetVSCBuffer(context, 8);
        }


        public override void UnbindResources(ID3D11DeviceContext context)
        {
            context.VSSetConstantBuffer(0, null);
            context.VSSetConstantBuffer(1, null);
            context.VSSetConstantBuffer(2, null);
            context.VSSetConstantBuffer(3, null);
            context.PSSetConstantBuffer(0, null);
            context.VSSetSampler(0, null);
            context.PSSetSampler(0, null);
            context.PSSetShaderResource(0, null);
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
            if (texsamplerc != null)
            {
                texsamplerc.Dispose();
                texsamplerc = null;
            }

            foreach (ID3D11InputLayout layout in layouts.Values)
            {
                layout.Dispose();
            }
            layouts.Clear();

            VSSceneVars.Dispose();
            VSEntityVars.Dispose();
            VSModelVars.Dispose();
            GeomVars.Dispose();
            BoneMatrices.Dispose();
            ClothVertices.Dispose();


            shadowps.Dispose();
            shadowvs.Dispose();
            shadowvs_skin.Dispose();

            disposed = true;
        }
    }
}
