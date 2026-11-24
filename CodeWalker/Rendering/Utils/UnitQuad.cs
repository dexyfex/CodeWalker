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
    public class UnitQuad
    {
        public ID3D11Buffer VertexBuffer { get; set; }
        public ID3D11Buffer IndexBuffer { get; set; }

        private VertexBufferBinding vbbinding;

        public UnitQuad(ID3D11Device device, bool invert = false)
        {
            VertexBuffer = device.CreateBuffer(new[]
            {
                //position (x4), texture (x2)
                -1.0f, -1.0f, 0.0f, 1.0f, 0.0f, 1.0f,       1.0f, -1.0f, 0.0f, 1.0f, 1.0f, 1.0f,
                -1.0f,  1.0f, 0.0f, 1.0f, 0.0f, 0.0f,       1.0f,  1.0f, 0.0f, 1.0f, 1.0f, 0.0f,
                //new Vector4(-1.0f, -1.0f, 0.0f, 1.0f), new Vector4(1.0f, -1.0f, 0.0f, 1.0f),
                //new Vector4(-1.0f,  1.0f, 0.0f, 1.0f), new Vector4(1.0f,  1.0f, 0.0f, 1.0f),
                //new Vector4(-0.5f, -0.5f, 0.5f, 1.0f), new Vector4(0.5f, -0.5f, 0.5f, 1.0f),
                //new Vector4(-0.5f,  0.5f, 0.5f, 1.0f), new Vector4(0.5f,  0.5f, 0.5f, 1.0f),
            }, BindFlags.VertexBuffer);
            if (invert)
            {
                IndexBuffer = device.CreateBuffer(new[]
                {
                    0u,1u,2u,1u,3u,2u
                }, BindFlags.IndexBuffer);
            }
            else
            {
                IndexBuffer = device.CreateBuffer(new[]
                {
                    0u,2u,1u,1u,2u,3u
                }, BindFlags.IndexBuffer);
            }

            vbbinding = new VertexBufferBinding(VertexBuffer, 24, 0);
        }


        public void Draw(ID3D11DeviceContext context)
        {
            context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            context.IASetVertexBuffer(0, vbbinding);
            context.IASetIndexBuffer(IndexBuffer, Format.R32_UInt, 0);
            context.DrawIndexed(6, 0, 0);
        }
        public void DrawInstanced(ID3D11DeviceContext context, int instcount)
        {
            context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            context.IASetVertexBuffer(0, vbbinding);
            context.IASetIndexBuffer(IndexBuffer, Format.R32_UInt, 0);
            context.DrawIndexedInstanced(6, (uint)instcount, 0, 0, 0);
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
                new InputElementDescription("POSITION", 0, Format.R32G32B32A32_Float, 0, 0),
                new InputElementDescription("TEXCOORD", 0, Format.R32G32_Float, 16, 0),
            };
        }

    }
}
