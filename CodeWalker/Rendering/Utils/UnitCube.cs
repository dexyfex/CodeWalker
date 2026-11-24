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
    public class UnitCube
    {
        private ID3D11Buffer VertexBuffer { get; set; }
        private ID3D11Buffer IndexBuffer { get; set; }
        private ID3D11InputLayout InputLayout { get; set; }
        private VertexBufferBinding vbbinding;
        private bool issigned;
        private bool islines;
        private bool isnormals;
        private int indexcount;

        public UnitCube(ID3D11Device device, byte[] vsbytes, bool signed, bool lines, bool normals)
        {
            issigned = signed;
            islines = lines;
            isnormals = normals;

            if (normals)
            {
                InputLayout = device.CreateInputLayout(new[]
                {
                    new InputElementDescription("POSITION", 0, Format.R32G32B32A32_Float, 0, 0),
                    new InputElementDescription("NORMAL", 0, Format.R32G32B32A32_Float, 16, 0),
                }, vsbytes);
            }
            else
            {
                InputLayout = device.CreateInputLayout(new[]
                {
                    new InputElementDescription("POSITION", 0, Format.R32G32B32A32_Float, 0, 0),
                }, vsbytes);
            }


            if (signed)
            {
                if (normals)
                {
                    VertexBuffer = device.CreateBuffer(new[]
                    {
                        //position (x4), normal (x3)
                        //-Z face
                        -1.0f, -1.0f, -1.0f, 1.0f,  0.0f,0.0f,-1.0f,0.0f,       1.0f, -1.0f, -1.0f, 1.0f,  0.0f,0.0f,-1.0f,0.0f,
                        -1.0f,  1.0f, -1.0f, 1.0f,  0.0f,0.0f,-1.0f,0.0f,       1.0f,  1.0f, -1.0f, 1.0f,  0.0f,0.0f,-1.0f,0.0f,
                        //+Z face
                        -1.0f, -1.0f,  1.0f, 1.0f,  0.0f,0.0f,1.0f,0.0f,        1.0f, -1.0f,  1.0f, 1.0f,  0.0f,0.0f,1.0f,0.0f,
                        -1.0f,  1.0f,  1.0f, 1.0f,  0.0f,0.0f,1.0f,0.0f,        1.0f,  1.0f,  1.0f, 1.0f,  0.0f,0.0f,1.0f,0.0f,
                        //-Y face
                        -1.0f, -1.0f, -1.0f, 1.0f,  0.0f,-1.0f,0.0f,0.0f,       1.0f, -1.0f, -1.0f, 1.0f,  0.0f,-1.0f,0.0f,0.0f,
                        -1.0f, -1.0f,  1.0f, 1.0f,  0.0f,-1.0f,0.0f,0.0f,       1.0f, -1.0f,  1.0f, 1.0f,  0.0f,-1.0f,0.0f,0.0f,
                        //+Y face
                        -1.0f,  1.0f, -1.0f, 1.0f,  0.0f,1.0f,0.0f,0.0f,        1.0f,  1.0f, -1.0f, 1.0f,  0.0f,1.0f,0.0f,0.0f,
                        -1.0f,  1.0f,  1.0f, 1.0f,  0.0f,1.0f,0.0f,0.0f,        1.0f,  1.0f,  1.0f, 1.0f,  0.0f,1.0f,0.0f,0.0f,
                        //-X face
                        -1.0f, -1.0f, -1.0f, 1.0f,  -1.0f,0.0f,0.0f,0.0f,      -1.0f,  1.0f, -1.0f, 1.0f,  -1.0f,0.0f,0.0f,0.0f,
                        -1.0f, -1.0f,  1.0f, 1.0f,  -1.0f,0.0f,0.0f,0.0f,      -1.0f,  1.0f,  1.0f, 1.0f,  -1.0f,0.0f,0.0f,0.0f,
                        //+X face
                         1.0f, -1.0f, -1.0f, 1.0f,  1.0f,0.0f,0.0f,0.0f,        1.0f,  1.0f, -1.0f, 1.0f,  1.0f,0.0f,0.0f,0.0f,
                         1.0f, -1.0f,  1.0f, 1.0f,  1.0f,0.0f,0.0f,0.0f,        1.0f,  1.0f,  1.0f, 1.0f,  1.0f,0.0f,0.0f,0.0f,
                    }, BindFlags.VertexBuffer);
                    vbbinding = new VertexBufferBinding(VertexBuffer, 32, 0);
                }
                else
                {
                    VertexBuffer = device.CreateBuffer(new[]
                    {
                        //position (x4)
                        -1.0f, -1.0f, -1.0f, 1.0f,       1.0f, -1.0f, -1.0f, 1.0f,
                        -1.0f,  1.0f, -1.0f, 1.0f,       1.0f,  1.0f, -1.0f, 1.0f,
                        -1.0f, -1.0f,  1.0f, 1.0f,       1.0f, -1.0f,  1.0f, 1.0f,
                        -1.0f,  1.0f,  1.0f, 1.0f,       1.0f,  1.0f,  1.0f, 1.0f,
                    }, BindFlags.VertexBuffer);
                    vbbinding = new VertexBufferBinding(VertexBuffer, 16, 0);
                }
            }
            else
            {
                if (normals)
                {
                    VertexBuffer = device.CreateBuffer(new[]
                    {
                        //position (x4), normal (x3)
                        //-Z face
                        0.0f, 0.0f, 0.0f, 1.0f,  0.0f,0.0f,-1.0f,0.0f,      1.0f, 0.0f, 0.0f, 1.0f,  0.0f,0.0f,-1.0f,0.0f,
                        0.0f, 1.0f, 0.0f, 1.0f,  0.0f,0.0f,-1.0f,0.0f,      1.0f, 1.0f, 0.0f, 1.0f,  0.0f,0.0f,-1.0f,0.0f,
                        //+Z face
                        0.0f, 0.0f, 1.0f, 1.0f,  0.0f,0.0f,1.0f,0.0f,       1.0f, 0.0f, 1.0f, 1.0f,  0.0f,0.0f,1.0f,0.0f,
                        0.0f, 1.0f, 1.0f, 1.0f,  0.0f,0.0f,1.0f,0.0f,       1.0f, 1.0f, 1.0f, 1.0f,  0.0f,0.0f,1.0f,0.0f,
                        //-Y face
                        0.0f, 0.0f, 0.0f, 1.0f,  0.0f,-1.0f,0.0f,0.0f,      1.0f, 0.0f, 0.0f, 1.0f,  0.0f,-1.0f,0.0f,0.0f,
                        0.0f, 0.0f, 1.0f, 1.0f,  0.0f,-1.0f,0.0f,0.0f,      1.0f, 0.0f, 1.0f, 1.0f,  0.0f,-1.0f,0.0f,0.0f,
                        //+Y face
                        0.0f, 1.0f, 0.0f, 1.0f,  0.0f,1.0f,0.0f,0.0f,       1.0f, 1.0f, 0.0f, 1.0f,  0.0f,1.0f,0.0f,0.0f,
                        0.0f, 1.0f, 1.0f, 1.0f,  0.0f,1.0f,0.0f,0.0f,       1.0f, 1.0f, 1.0f, 1.0f,  0.0f,1.0f,0.0f,0.0f,
                        //-X face
                        0.0f, 0.0f, 0.0f, 1.0f,  -1.0f,0.0f,0.0f,0.0f,      0.0f, 1.0f, 0.0f, 1.0f,  -1.0f,0.0f,0.0f,0.0f,
                        0.0f, 0.0f, 1.0f, 1.0f,  -1.0f,0.0f,0.0f,0.0f,      0.0f, 1.0f, 1.0f, 1.0f,  -1.0f,0.0f,0.0f,0.0f,
                        //+X face
                        1.0f, 0.0f, 0.0f, 1.0f,  1.0f,0.0f,0.0f,0.0f,       1.0f, 1.0f, 0.0f, 1.0f,  1.0f,0.0f,0.0f,0.0f,
                        1.0f, 0.0f, 1.0f, 1.0f,  1.0f,0.0f,0.0f,0.0f,       1.0f, 1.0f, 1.0f, 1.0f,  1.0f,0.0f,0.0f,0.0f,
                    }, BindFlags.VertexBuffer);
                    vbbinding = new VertexBufferBinding(VertexBuffer, 32, 0);
                }
                else
                {
                    VertexBuffer = device.CreateBuffer(new[]
                    {
                        //position (x4)
                        0.0f, 0.0f, 0.0f, 1.0f,       1.0f, 0.0f, 0.0f, 1.0f,
                        0.0f, 1.0f, 0.0f, 1.0f,       1.0f, 1.0f, 0.0f, 1.0f,
                        0.0f, 0.0f, 1.0f, 1.0f,       1.0f, 0.0f, 1.0f, 1.0f,
                        0.0f, 1.0f, 1.0f, 1.0f,       1.0f, 1.0f, 1.0f, 1.0f,
                    }, BindFlags.VertexBuffer);
                    vbbinding = new VertexBufferBinding(VertexBuffer, 16, 0);
                }
            }
            if (lines)
            {
                IndexBuffer = device.CreateBuffer(new uint[]
                {
                    0,1,1,3,3,2,2,0,
                    4,5,5,7,7,6,6,4,
                    0,4,1,5,3,7,2,6,
                }, BindFlags.IndexBuffer);
                indexcount = 24;
            }
            else
            {
                if (normals)
                {
                    IndexBuffer = device.CreateBuffer(new uint[]
                    {
                        0,2,1,1,2,3,
                        4,5,6,5,7,6,
                        8,9,10,9,11,10,
                        12,14,13,13,14,15,
                        16,18,17,17,18,19,
                        20,21,22,21,23,22
                    }, BindFlags.IndexBuffer);
                    indexcount = 36;
                }
                else
                {
                    IndexBuffer = device.CreateBuffer(new uint[]
                    {
                        0,2,1,1,2,3,
                        4,5,6,5,7,6,
                        //todo: other faces
                    }, BindFlags.IndexBuffer);
                    indexcount = 12; //36..
                }
           }

        }


        public void Draw(ID3D11DeviceContext context)
        {
            context.IASetInputLayout(InputLayout);

            if (islines)
            {
                context.IASetPrimitiveTopology(PrimitiveTopology.LineList);
            }
            else
            {
                context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            }
            context.IASetVertexBuffer(0, vbbinding);
            context.IASetIndexBuffer(IndexBuffer, Vortice.DXGI.Format.R32_UInt, 0);

            context.DrawIndexed((uint)indexcount, 0, 0);
        }

        public void DrawInstanced(ID3D11DeviceContext context, int count)
        {
            context.IASetInputLayout(InputLayout);

            if (islines)
            {
                context.IASetPrimitiveTopology(PrimitiveTopology.LineList);
            }
            else
            {
                context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
            }
            context.IASetVertexBuffer(0, vbbinding);
            context.IASetIndexBuffer(IndexBuffer, Vortice.DXGI.Format.R32_UInt, 0);

            context.DrawIndexedInstanced((uint)indexcount, (uint)count, 0, 0, 0);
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
            if (InputLayout != null)
            {
                InputLayout.Dispose();
                InputLayout = null;
            }
        }

    }
}
