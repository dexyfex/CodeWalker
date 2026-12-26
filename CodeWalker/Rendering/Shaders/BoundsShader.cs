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

    public struct BoundingSphereVSSceneVars
    {
        public Matrix4x4 ViewProj;
        public Matrix4x4 ViewInv;
        public float SegmentCount;
        public float VertexCount;
        public float Pad1;
        public float Pad2;
    }
    public struct BoundingSphereVSSphereVars
    {
        public Vector3 Center;
        public float Radius;
    }
    public struct BoundingBoxVSSceneVars
    {
        public Matrix4x4 ViewProj;
    }
    public struct BoundingBoxVSBoxVars
    {
        public Quaternion Orientation;
        public Vector4 BBMin;
        public Vector4 BBRng; //max-min
        public Vector3 CamRel;
        public float Pad1;
        public Vector3 Scale;
        public float Pad2;
    }
    public struct BoundsPSColourVars
    {
        public Vector4 Colour;
    }


    public class BoundsShader : Shader, IDisposable
    {
        bool disposed = false;

        BoundsShaderMode mode = BoundsShaderMode.Sphere;
        ID3D11VertexShader spherevs;
        ID3D11VertexShader boxvs;
        ID3D11PixelShader boundsps;

        GpuVarsBuffer<BoundingSphereVSSceneVars> VSSphereSceneVars;
        GpuVarsBuffer<BoundingSphereVSSphereVars> VSSphereVars;
        GpuVarsBuffer<BoundingBoxVSSceneVars> VSBoxSceneVars;
        GpuVarsBuffer<BoundingBoxVSBoxVars> VSBoxVars;
        GpuVarsBuffer<BoundsPSColourVars> PSColourVars;

        int SegmentCount = 64;
        int VertexCount = 65;
        UnitCube cube;

        public BoundsShader(ID3D11Device device)
        {
            byte[] spherevsbytes = PathUtil.ReadAllBytes("Shaders\\BoundingSphereVS.cso");
            byte[] boxvsbytes = PathUtil.ReadAllBytes("Shaders\\BoundingBoxVS.cso");
            byte[] psbytes = PathUtil.ReadAllBytes("Shaders\\BoundsPS.cso");

            spherevs = device.CreateVertexShader(spherevsbytes);
            boxvs = device.CreateVertexShader(boxvsbytes);
            boundsps = device.CreatePixelShader(psbytes);

            VSSphereSceneVars = new GpuVarsBuffer<BoundingSphereVSSceneVars>(device);
            VSSphereVars = new GpuVarsBuffer<BoundingSphereVSSphereVars>(device);
            VSBoxSceneVars = new GpuVarsBuffer<BoundingBoxVSSceneVars>(device);
            VSBoxVars = new GpuVarsBuffer<BoundingBoxVSBoxVars>(device);
            PSColourVars = new GpuVarsBuffer<BoundsPSColourVars>(device);

            cube = new UnitCube(device, boxvsbytes, false, true, false);
        }


        public void SetMode(BoundsShaderMode m)
        {
            mode = m;
        }

        public override void SetShader(ID3D11DeviceContext context)
        {
            switch (mode)
            {
                default:
                case BoundsShaderMode.Sphere:
                    context.VSSetShader(spherevs);
                    break;
                case BoundsShaderMode.Box:
                    context.VSSetShader(boxvs);
                    break;
            }
            context.PSSetShader(boundsps);
        }

        public override bool SetInputLayout(ID3D11DeviceContext context, VertexType type)
        {
            //switch (mode)
            //{
            //    default:
            //    case BoundsShaderMode.Sphere:
            //        context.IASetInputLayout(null);
            //        break;
            //    case BoundsShaderMode.Box:
            //        context.IASetInputLayout(cube.InputLayout);
            //        break;
            //}
            return true;
        }

        public override void SetSceneVars(ID3D11DeviceContext context, Camera camera, Shadowmap shadowmap, ShaderGlobalLights lights)
        {
            switch (mode)
            {
                default:
                case BoundsShaderMode.Sphere:
                    VSSphereSceneVars.Vars.ViewProj = Matrix4x4.Transpose(camera.ViewProjMatrix);
                    VSSphereSceneVars.Vars.ViewInv = Matrix4x4.Transpose(camera.ViewInvMatrix);
                    VSSphereSceneVars.Vars.SegmentCount = (float)SegmentCount;
                    VSSphereSceneVars.Vars.VertexCount = (float)VertexCount;
                    VSSphereSceneVars.Update(context);
                    VSSphereSceneVars.SetVSCBuffer(context, 0);
                    break;
                case BoundsShaderMode.Box:
                    VSBoxSceneVars.Vars.ViewProj = Matrix4x4.Transpose(camera.ViewProjMatrix);
                    VSBoxSceneVars.Update(context);
                    VSBoxSceneVars.SetVSCBuffer(context, 0);
                    break;
            }
        }

        public void SetSphereVars(ID3D11DeviceContext context, Vector3 center, float radius)
        {
            VSSphereVars.Vars.Center = center;
            VSSphereVars.Vars.Radius = radius;
            VSSphereVars.Update(context);
            VSSphereVars.SetVSCBuffer(context, 1);
        }

        public void SetBoxVars(ID3D11DeviceContext context, Vector3 camrel, Vector3 bbmin, Vector3 bbmax, Quaternion orientation, Vector3 scale)
        {
            VSBoxVars.Vars.Orientation = orientation;
            VSBoxVars.Vars.BBMin = new Vector4(bbmin, 0.0f);
            VSBoxVars.Vars.BBRng = new Vector4(bbmax - bbmin, 0.0f);
            VSBoxVars.Vars.CamRel = camrel;
            VSBoxVars.Vars.Scale = scale;
            VSBoxVars.Update(context);
            VSBoxVars.SetVSCBuffer(context, 1);
        }

        public void SetColourVars(ID3D11DeviceContext context, Vector4 colour)
        {
            PSColourVars.Vars.Colour = colour;
            PSColourVars.Update(context);
            PSColourVars.SetPSCBuffer(context, 0);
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
            context.PSSetConstantBuffer(0, null);
            context.VSSetShader(null);
            context.PSSetShader(null);
        }


        public void DrawSphere(ID3D11DeviceContext context)
        {
            context.IASetInputLayout(null);
            context.IASetIndexBuffer(null, Format.Unknown, 0);
            context.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.LineStrip);
            context.Draw((uint)VertexCount, 0);
        }

        public void DrawBox(ID3D11DeviceContext context)
        {
            cube.Draw(context);
        }


        public void Dispose()
        {
            if (disposed) return;

            VSSphereSceneVars.Dispose();
            VSSphereVars.Dispose();
            VSBoxSceneVars.Dispose();
            VSBoxVars.Dispose();
            PSColourVars.Dispose();

            cube.Dispose();

            boundsps.Dispose();
            boxvs.Dispose();
            spherevs.Dispose();

            disposed = true;
        }

    }

    public enum BoundsShaderMode
    {
        None = 0,
        Sphere = 1,
        Box = 2,
    }

}
