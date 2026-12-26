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

    public struct PathShaderVSSceneVars
    {
        public Matrix4x4 ViewProj;
        public Vector4 CameraPos;
        public Vector4 LightColour;
    }


    public class PathShader : Shader, IDisposable
    {
        bool disposed = false;

        ID3D11VertexShader boxvs;
        ID3D11PixelShader boxps;
        ID3D11VertexShader dynvs;
        ID3D11VertexShader vs;
        ID3D11PixelShader ps;

        GpuVarsBuffer<PathShaderVSSceneVars> VSSceneVars;

        ID3D11InputLayout layout;

        UnitCube cube;

        bool UseDynamicVerts = false;
        GpuCBuffer<VertexTypePC> vertices; //for selection polys/lines use


        public PathShader(ID3D11Device device)
        {
            byte[] boxvsbytes = PathUtil.ReadAllBytes("Shaders\\PathBoxVS.cso");
            byte[] boxpsbytes = PathUtil.ReadAllBytes("Shaders\\PathBoxPS.cso");
            byte[] dynvsbytes = PathUtil.ReadAllBytes("Shaders\\PathDynVS.cso");
            byte[] vsbytes = PathUtil.ReadAllBytes("Shaders\\PathVS.cso");
            byte[] psbytes = PathUtil.ReadAllBytes("Shaders\\PathPS.cso");


            boxvs = device.CreateVertexShader(boxvsbytes);
            boxps = device.CreatePixelShader(boxpsbytes);
            dynvs = device.CreateVertexShader(dynvsbytes);
            vs = device.CreateVertexShader(vsbytes);
            ps = device.CreatePixelShader(psbytes);

            VSSceneVars = new GpuVarsBuffer<PathShaderVSSceneVars>(device);

            layout = device.CreateInputLayout(VertexTypeGTAV.GetLayout(VertexType.PC), vsbytes);

            cube = new UnitCube(device, boxvsbytes, true, false, true);

            vertices = new GpuCBuffer<VertexTypePC>(device, 1000); //should be more than needed....
        }


        public override void SetShader(ID3D11DeviceContext context)
        {
            if (UseDynamicVerts)
            {
                context.VSSetShader(dynvs);
                //context.IASetVertexBuffer(0, null);
                context.IASetIndexBuffer(null, Format.Unknown, 0);
            }
            else
            {
                context.VSSetShader(vs);
            }
            context.PSSetShader(ps);
        }

        public override bool SetInputLayout(ID3D11DeviceContext context, VertexType type)
        {
            if (UseDynamicVerts)
            {
                context.IASetInputLayout(null);
            }
            else
            {
                context.IASetInputLayout(layout);
            }
            return true;
        }

        public override void SetSceneVars(ID3D11DeviceContext context, Camera camera, Shadowmap shadowmap, ShaderGlobalLights lights)
        {
            VSSceneVars.Vars.ViewProj = Matrix4x4.Transpose(camera.ViewProjMatrix);
            VSSceneVars.Vars.CameraPos = new Vector4(camera.Position, 0.0f);
            VSSceneVars.Vars.LightColour = new Vector4(1.0f, 1.0f, 1.0f, lights.HdrIntensity * 2.0f);
            VSSceneVars.Update(context);
            VSSceneVars.SetVSCBuffer(context, 0);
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


        public void RenderBatches(ID3D11DeviceContext context, List<RenderablePathBatch> batches, Camera camera, ShaderGlobalLights lights)
        {
            UseDynamicVerts = false;
            SetShader(context);
            SetInputLayout(context, VertexType.PC);
            SetSceneVars(context, camera, null, lights);

            context.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
            context.IASetIndexBuffer(null, Format.R16_UInt, 0);
            for (int i = 0; i < batches.Count; i++)
            {
                var pbatch = batches[i];

                if (pbatch.TriangleVertexBuffer == null) continue;
                if (pbatch.TriangleVertexCount == 0) continue;

                context.IASetVertexBuffer(0, pbatch.TriangleVBBinding);
                context.Draw((uint)pbatch.TriangleVertexCount, 0);
            }

            context.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.LineList);
            context.IASetIndexBuffer(null, Format.R16_UInt, 0);
            for (int i = 0; i < batches.Count; i++)
            {
                var pbatch = batches[i];

                if (pbatch.PathVertexBuffer == null) continue;
                if (pbatch.PathVertexCount == 0) continue;

                context.IASetVertexBuffer(0, pbatch.PathVBBinding);
                context.Draw((uint)pbatch.PathVertexCount, 0);
            }


            context.VSSetShader(boxvs);
            context.PSSetShader(boxps);

            VSSceneVars.SetVSCBuffer(context, 0);

            foreach (var batch in batches)
            {
                if (batch.NodeBuffer == null) continue;

                context.VSSetShaderResource(0, batch.NodeBuffer.SRV);

                cube.DrawInstanced(context, batch.Nodes.Length);
            }

            UnbindResources(context);
        }

        public void RenderTriangles(ID3D11DeviceContext context, List<VertexTypePC> verts, Camera camera, ShaderGlobalLights lights)
        {
            UseDynamicVerts = true;
            SetShader(context);
            SetInputLayout(context, VertexType.PC);
            SetSceneVars(context, camera, null, lights);

            int drawn = 0;
            int tricount = verts.Count / 3;
            int maxcount = vertices.StructCount / 3;
            while (drawn < tricount)
            {
                vertices.Clear();

                int offset = drawn*3;
                int bcount = Math.Min(tricount - drawn, maxcount);
                for (int i = 0; i < bcount; i++)
                {
                    int t = offset + (i * 3);
                    vertices.Add(verts[t + 0]);
                    vertices.Add(verts[t + 1]);
                    vertices.Add(verts[t + 2]);
                }
                drawn += bcount;

                vertices.Update(context);
                vertices.SetVSResource(context, 0);

                context.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.TriangleList);
                context.Draw((uint)vertices.CurrentCount, 0);
            }

        }

        public void RenderLines(ID3D11DeviceContext context, List<VertexTypePC> verts, Camera camera, ShaderGlobalLights lights)
        {
            UseDynamicVerts = true;
            SetShader(context);
            SetInputLayout(context, VertexType.PC);
            SetSceneVars(context, camera, null, lights);

            int drawn = 0;
            int linecount = verts.Count / 2;
            int maxcount = vertices.StructCount / 2;
            while (drawn < linecount)
            {
                vertices.Clear();

                int offset = drawn * 2;
                int bcount = Math.Min(linecount - drawn, maxcount);
                for (int i = 0; i < bcount; i++)
                {
                    int t = offset + (i * 2);
                    vertices.Add(verts[t + 0]);
                    vertices.Add(verts[t + 1]);
                }
                drawn += bcount;

                vertices.Update(context);
                vertices.SetVSResource(context, 0);

                context.IASetPrimitiveTopology(Vortice.Direct3D.PrimitiveTopology.LineList);
                context.Draw((uint)vertices.CurrentCount, 0);
            }
        }




        public override void UnbindResources(ID3D11DeviceContext context)
        {
            context.VSSetConstantBuffer(0, null);
            context.VSSetShaderResource(0, null);
            context.VSSetShader(null);
            context.PSSetShader(null);
        }



        public void Dispose()
        {
            if (disposed) return;
            disposed = true;

            VSSceneVars.Dispose();

            vertices.Dispose();

            layout.Dispose();
            cube.Dispose();

            ps.Dispose();
            vs.Dispose();
            dynvs.Dispose();
            boxvs.Dispose();
            boxps.Dispose();
        }

    }

}
