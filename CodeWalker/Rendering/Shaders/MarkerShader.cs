using CodeWalker.Mathematics;
using System.Numerics;
using Vortice.Direct3D11;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MapFlags = Vortice.Direct3D11.MapFlags;
using CodeWalker.GameFiles;
using System.IO;
using Vortice.DXGI;
using CodeWalker.World;

namespace CodeWalker.Rendering
{

    public struct MarkerShaderVSSceneVars
    {
        public Matrix4x4 ViewProj;
        public Matrix4x4 ViewInv;
        public Vector4 ScreenScale; //xy = 1/wh
    }
    public struct MarkerShaderVSMarkerVars
    {
        public Vector4 CamRel;
        public Vector2 Size;
        public Vector2 Offset;
    }

    public class MarkerShader : Shader, IDisposable
    {
        bool disposed = false;

        ID3D11VertexShader markervs;
        ID3D11PixelShader markerps;

        GpuVarsBuffer<MarkerShaderVSSceneVars> VSSceneVars;
        GpuVarsBuffer<MarkerShaderVSMarkerVars> VSMarkerVars;

        ID3D11SamplerState texsampler;

        ID3D11InputLayout layout;


        public MarkerShader(ID3D11Device device)
        {
            byte[] vsbytes = PathUtil.ReadAllBytes("Shaders\\MarkerVS.cso");
            byte[] psbytes = PathUtil.ReadAllBytes("Shaders\\MarkerPS.cso");

            markervs = device.CreateVertexShader(vsbytes);
            markerps = device.CreatePixelShader(psbytes);

            VSSceneVars = new GpuVarsBuffer<MarkerShaderVSSceneVars>(device);
            VSMarkerVars = new GpuVarsBuffer<MarkerShaderVSMarkerVars>(device);

            layout = device.CreateInputLayout(new[]
            {
                new InputElementDescription("POSITION", 0, Format.R32G32B32A32_Float, 0, 0),
                new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, 16, 0),
            }, vsbytes);

            texsampler = device.CreateSamplerState(new SamplerDescription()
            {
                AddressU = TextureAddressMode.Clamp,
                AddressV = TextureAddressMode.Clamp,
                AddressW = TextureAddressMode.Clamp,
                BorderColor = Color.Transparent.ToVortice(),
                ComparisonFunc = ComparisonFunction.Always,
                Filter = Filter.MinMagMipLinear,
                MaxAnisotropy = 1,
                MaxLOD = float.MaxValue,
                MinLOD = 0,
                MipLODBias = 0,
            });

        }




        public override void SetShader(ID3D11DeviceContext context)
        {
            context.VSSetShader(markervs);
            context.PSSetShader(markerps);
        }

        public override bool SetInputLayout(ID3D11DeviceContext context, VertexType type)
        {
            context.IASetInputLayout(layout);
            return true;
        }


        public override void SetSceneVars(ID3D11DeviceContext context, Camera camera, Shadowmap shadowmap, ShaderGlobalLights lights)
        {
            VSSceneVars.Vars.ViewProj = Matrix4x4.Transpose(camera.ViewProjMatrix);
            VSSceneVars.Vars.ViewInv = Matrix4x4.Transpose(camera.ViewInvMatrix);
            VSSceneVars.Vars.ScreenScale = new Vector4(0.5f / camera.Width, 0.5f / camera.Height, camera.Width, camera.Height);
            VSSceneVars.Update(context);
            VSSceneVars.SetVSCBuffer(context, 0);
        }

        public void SetMarkerVars(ID3D11DeviceContext context, Vector3 camrel, Vector2 size, Vector2 offset)
        {
            VSMarkerVars.Vars.CamRel = new Vector4(camrel, 0.0f);
            VSMarkerVars.Vars.Size = size;
            VSMarkerVars.Vars.Offset = offset;
            VSMarkerVars.Update(context);
            VSMarkerVars.SetVSCBuffer(context, 1);
        }

        public void SetTexture(ID3D11DeviceContext context, ID3D11ShaderResourceView srv)
        {
            context.PSSetSampler(0, texsampler);
            context.PSSetShaderResource(0, srv);
        }

        public override void SetEntityVars(ID3D11DeviceContext context, ref RenderableInst rend)
        {
            //don't use this one
        }
        public override void SetModelVars(ID3D11DeviceContext context, RenderableModel model)
        {
            //don't use this
        }
        public override void SetGeomVars(ID3D11DeviceContext context, RenderableGeometry geom)
        {
            //don't use this
        }

        public override void UnbindResources(ID3D11DeviceContext context)
        {
            context.VSSetConstantBuffer(0, null);
            context.VSSetConstantBuffer(1, null);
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

            layout.Dispose();

            VSSceneVars.Dispose();
            VSMarkerVars.Dispose();

            markerps.Dispose();
            markervs.Dispose();

            disposed = true;
        }

    }
}
