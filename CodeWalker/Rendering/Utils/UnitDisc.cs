using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using CodeWalker.Mathematics;
using System.Numerics;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace CodeWalker.Rendering
{
    public class UnitDisc
    {
        public int SegmentCount { get; set; }
        public int IndexCount { get; set; }
        public ID3D11Buffer VertexBuffer { get; set; }
        public ID3D11Buffer IndexBuffer { get; set; }

        private VertexBufferBinding vbbinding;

        public UnitDisc(ID3D11Device device, int segmentCount, bool invert = false)
        {
            SegmentCount = segmentCount;
            List<Vector3> verts = new List<Vector3>();
            List<uint> inds = new List<uint>();
            verts.Add(Vector3.Zero);
            float incr = (float)Math.PI * 2.0f / segmentCount;
            for (int i = 0; i < segmentCount; i++)
            {
                float a = incr * i;
                float px = (float)Math.Sin(a);
                float py = (float)Math.Cos(a);
                verts.Add(new Vector3(px, py, 0));
            }
            for (int i = 0; i < segmentCount; i++)
            {
                uint ci = (uint)((i == 0) ? segmentCount : i);
                uint ni = (uint)i + 1;
                inds.Add(0);
                inds.Add(invert ? ni : ci);
                inds.Add(invert ? ci : ni);
            }
            IndexCount = inds.Count;

            VertexBuffer = device.CreateBuffer(verts.ToArray(), BindFlags.VertexBuffer);
            IndexBuffer = device.CreateBuffer(inds.ToArray(), BindFlags.IndexBuffer);
            vbbinding = new VertexBufferBinding(VertexBuffer, 12, 0);
        }


        public void Draw(ID3D11DeviceContext context)
        {
            context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            context.IASetVertexBuffer(0, vbbinding);
            context.IASetIndexBuffer(IndexBuffer, Format.R32_UInt, 0);
            context.DrawIndexed((uint)IndexCount, 0, 0);
        }
        public void DrawInstanced(ID3D11DeviceContext context, int instcount)
        {
            context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            context.IASetVertexBuffer(0, vbbinding);
            context.IASetIndexBuffer(IndexBuffer, Format.R32_UInt, 0);
            context.DrawIndexedInstanced((uint)IndexCount, (uint)instcount, 0, 0, 0);
        }

        public void Dispose()
        {
            if (VertexBuffer != null)
            {
                VertexBuffer.Dispose();
                VertexBuffer = null;
            }
            if (IndexBuffer != null)
            {
                IndexBuffer.Dispose();
                IndexBuffer = null;
            }
        }

        public InputElementDescription[] GetLayout()
        {
            return new[]
            {
                new InputElementDescription("POSITION", 0, Format.R32G32B32_Float, 0, 0),
            };
        }


    }
}
