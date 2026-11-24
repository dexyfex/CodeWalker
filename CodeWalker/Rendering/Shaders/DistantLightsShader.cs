using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CodeWalker.GameFiles;
using CodeWalker.Mathematics;
using System.Numerics;
using Vortice.Direct3D11;
using System.IO;
using Vortice.DXGI;
using MapFlags = Vortice.Direct3D11.MapFlags;
using CodeWalker.World;

namespace CodeWalker.Rendering
{
    public struct DistantLightsShaderVSSceneVars
    {
        public Matrix4x4 ViewProj;
        public Matrix4x4 ViewInv;
        public Vector3 CamPos;
        public float Pad0;
    }

    public class DistantLightsShader : Shader
    {
        bool disposed = false;

        ID3D11VertexShader lightsvs;
        ID3D11PixelShader lightsps;

        ID3D11InputLayout layout;

        ID3D11SamplerState texsampler;

        UnitQuad quad;

        GpuVarsBuffer<DistantLightsShaderVSSceneVars> VSSceneVars;


        public DistantLightsShader(ID3D11Device device)
        {
            byte[] vsbytes = PathUtil.ReadAllBytes("Shaders\\DistantLightsVS.cso");
            byte[] psbytes = PathUtil.ReadAllBytes("Shaders\\DistantLightsPS.cso");

            lightsvs = device.CreateVertexShader(vsbytes);
            lightsps = device.CreatePixelShader(psbytes);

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


            quad = new UnitQuad(device);

            VSSceneVars = new GpuVarsBuffer<DistantLightsShaderVSSceneVars>(device);

        }

        public override void SetShader(ID3D11DeviceContext context)
        {
            context.VSSetShader(lightsvs);
            context.PSSetShader(lightsps);
            SetInputLayout(context, VertexType.PT);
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
            VSSceneVars.Vars.CamPos = camera.Position;
            VSSceneVars.Update(context);
            VSSceneVars.SetVSCBuffer(context, 0);
        }
        public override void SetEntityVars(ID3D11DeviceContext context, ref RenderableInst rend)
        {
        }
        public override void SetModelVars(ID3D11DeviceContext context, RenderableModel model)
        {
        }
        public override void SetGeomVars(ID3D11DeviceContext context, RenderableGeometry geom)
        {
        }
        public override void UnbindResources(ID3D11DeviceContext context)
        {
            context.VSSetConstantBuffer(0, null);
            context.VSSetShaderResource(0, null);
            context.PSSetShaderResource(0, null);
            context.PSSetSampler(0, null);
        }


        public void RenderBatch(ID3D11DeviceContext context, RenderableDistantLODLights lights)
        {
            context.VSSetShaderResource(0, lights.InstanceBuffer.SRV);
            context.PSSetShaderResource(0, lights.Texture.ShaderResourceView);
            context.PSSetSampler(0, texsampler);

            quad.DrawInstanced(context, lights.InstanceCount);
        }


        public void Dispose()
        {
            if (disposed) return;

            VSSceneVars.Dispose();

            quad.Dispose();

            texsampler.Dispose();

            layout.Dispose();

            //VSSceneVars.Dispose();

            lightsps.Dispose();
            lightsvs.Dispose();

            disposed = true;
        }

    }
}
