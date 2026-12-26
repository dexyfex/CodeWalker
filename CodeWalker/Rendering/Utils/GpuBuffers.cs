using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Vortice.DXGI;
using MapFlags = Vortice.Direct3D11.MapFlags;
using Vortice.Direct3D11;
using CodeWalker.Mathematics;
using System.Numerics;
using Vortice.Direct3D;

namespace CodeWalker.Rendering
{
    public class GpuVarsBuffer<T> where T : unmanaged //shader vars buffer helper!
    {
        public int Size;
        public ID3D11Buffer Buffer;
        public T Vars;
        public bool Flag;//for external use
        public GpuVarsBuffer(ID3D11Device device)
        {
            Size = System.Runtime.InteropServices.Marshal.SizeOf<T>();// (sizeof(T));
            Buffer = device.CreateBuffer((uint)Size, BindFlags.ConstantBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write, ResourceOptionFlags.None, (uint)0);// //DXUtility::CreateShaderVarsBuffer(Size, name);
        }
        public void Dispose()
        {
            if (Buffer != null)
            {
                Buffer.Dispose();
                Buffer = null;
            }
        }
        public void Update(ID3D11DeviceContext context)
        {
            try
            {
                var dataBox = context.Map(Buffer, 0, MapMode.WriteDiscard, MapFlags.None);
                dataBox.Write(in Vars);
                context.Unmap(Buffer, 0);
            }
            catch { } //not much we can do about this except ignore it..
        }
        public void SetVSCBuffer(ID3D11DeviceContext context, int slot)
        {
            context.VSSetConstantBuffer((uint)slot, Buffer);
        }
        public void SetPSCBuffer(ID3D11DeviceContext context, int slot)
        {
            context.PSSetConstantBuffer((uint)slot, Buffer);
        }
    }


    public class GpuABuffer<T> where T : unmanaged //Dynamic GPU buffer of items updated by CPU, for array of structs used as a constant buffer
    {
        public int StructSize;
        public int StructCount;
        public int BufferSize;
        public ID3D11Buffer Buffer;

        public GpuABuffer(ID3D11Device device, int count)
        {
            StructCount = count;
            StructSize = System.Runtime.InteropServices.Marshal.SizeOf<T>();
            BufferSize = StructCount * StructSize;
            Buffer = device.CreateBuffer((uint)BufferSize, BindFlags.ConstantBuffer, ResourceUsage.Dynamic, CpuAccessFlags.Write, ResourceOptionFlags.None, (uint)0);
        }
        public void Dispose()
        {
            if (Buffer != null)
            {
                Buffer.Dispose();
                Buffer = null;
            }
        }
        public void Update(ID3D11DeviceContext context, T[] data)
        {
            var dataBox = context.Map(Buffer, 0, MapMode.WriteDiscard, MapFlags.None);
            dataBox.Write<T>(data.AsSpan(0, Math.Min(data.Length, StructCount)));
            context.Unmap(Buffer, 0);
        }

        public void SetVSCBuffer(ID3D11DeviceContext context, int slot)
        {
            context.VSSetConstantBuffer((uint)slot, Buffer);
        }
        public void SetPSCBuffer(ID3D11DeviceContext context, int slot)
        {
            context.PSSetConstantBuffer((uint)slot, Buffer);
        }

    }


    public class GpuSBuffer<T> where T : unmanaged //for static struct data as resource view
    {
        public int StructSize;
        public int StructCount;
        public int BufferSize;
        public ID3D11Buffer Buffer;
        public ID3D11ShaderResourceView SRV;
        public GpuSBuffer(ID3D11Device device, T[] data)
        {
            StructCount = data.Length;
            StructSize = System.Runtime.InteropServices.Marshal.SizeOf<T>();// (sizeof(T));
            BufferSize = StructCount * StructSize;
            //var ds = new DataStream(new DataPointer()
            Buffer = device.CreateBuffer(data, BindFlags.ShaderResource, ResourceUsage.Default, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, (uint)BufferSize, (uint)StructSize);
            //Buffer = device.CreateBuffer((uint)BufferSize, BindFlags.ShaderResource, ResourceUsage.Default, CpuAccessFlags.None, ResourceOptionFlags.BufferStructured, (uint)StructSize);
            SRV = DXUtility.CreateShaderResourceView(device, Buffer, Vortice.DXGI.Format.Unknown, Vortice.Direct3D.ShaderResourceViewDimension.Buffer, 0, 0, StructCount, 0);
        }
        public void Dispose()
        {
            if (SRV != null)
            {
                SRV.Dispose();
                SRV = null;
            }
            if (Buffer != null)
            {
                Buffer.Dispose();
                Buffer = null;
            }
        }
    }


    public class GpuCBuffer<T> where T : unmanaged //Dynamic GPU buffer of items updated by CPU
    {
        public int StructSize;
        public int StructCount;
        public int BufferSize;
        public int CurrentCount;
        public ID3D11Buffer Buffer;
        public ID3D11ShaderResourceView SRV;
        public List<T> Data;
        public T[] DataArray;

        public GpuCBuffer(ID3D11Device device, int count)
        {
            StructCount = count;
            StructSize = System.Runtime.InteropServices.Marshal.SizeOf<T>();// (sizeof(T));
            BufferSize = StructCount * StructSize;
            //Buffer = Buffer.Create<T>(device, BindFlags.ShaderResource, null, BufferSize, ResourceUsage.Dynamic, CpuAccessFlags.Write, ResourceOptionFlags.BufferStructured, StructSize);
            Buffer = device.CreateBuffer((uint)BufferSize, BindFlags.ShaderResource, ResourceUsage.Dynamic, CpuAccessFlags.Write, ResourceOptionFlags.BufferStructured, (uint)StructSize);
            SRV = DXUtility.CreateShaderResourceView(device, Buffer, Vortice.DXGI.Format.Unknown, Vortice.Direct3D.ShaderResourceViewDimension.Buffer, 0, 0, StructCount, 0);
            Data = new List<T>(count);
            DataArray = new T[count];
        }
        public void Dispose()
        {
            if (SRV != null)
            {
                SRV.Dispose();
                SRV = null;
            }
            if (Buffer != null)
            {
                Buffer.Dispose();
                Buffer = null;
            }
        }

        public void Clear()
        {
            Data.Clear();
            CurrentCount = 0;
        }
        public bool Add(T item)
        {
            if (CurrentCount < StructCount)
            {
                Data.Add(item);
                CurrentCount++;
                return true;
            }
            return false;
        }

        public void Update(ID3D11DeviceContext context)
        {
            for (int i = 0; i < CurrentCount; i++)
            {
                DataArray[i] = Data[i];
            }
            var dataBox = context.Map(Buffer, 0, MapMode.WriteDiscard, MapFlags.None);
            dataBox.Write<T>(DataArray.AsSpan(0, CurrentCount));
            context.Unmap(Buffer, 0);
        }
        public void Update(ID3D11DeviceContext context, T[] data)
        {
            var dataBox = context.Map(Buffer, 0, MapMode.WriteDiscard, MapFlags.None);
            dataBox.Write<T>(data);
            context.Unmap(Buffer, 0);
        }

        public void SetVSResource(ID3D11DeviceContext context, int slot)
        {
            context.VSSetShaderResource((uint)slot, SRV);
        }
        public void SetPSResource(ID3D11DeviceContext context, int slot)
        {
            context.PSSetShaderResource((uint)slot, SRV);
        }

    }


    public class GpuBuffer<T> where T : unmanaged //Dynamic GPU buffer of items updated by compute shader
    {
        public int StructSize;
        public int StructCount;
        public int ItemTotalSize;
        public int ItemCount;
        public int Size;
        public ID3D11Buffer Buffer;
        public ID3D11ShaderResourceView SRV;
        public ID3D11UnorderedAccessView UAV;

        public GpuBuffer(ID3D11Device device, int itemSize, int itemCount)
        {
            StructSize = System.Runtime.InteropServices.Marshal.SizeOf<T>();// sizeof(T)),
            StructCount = itemCount * itemSize;
            ItemTotalSize = itemSize * StructSize;
            ItemCount = itemCount;
            Size = StructSize * itemSize * itemCount;
            Buffer = DXUtility.CreateBuffer(device, Size, ResourceUsage.Default, BindFlags.ShaderResource | BindFlags.UnorderedAccess, 0, ResourceOptionFlags.BufferStructured, StructSize);
            SRV = DXUtility.CreateShaderResourceView(device, Buffer, Format.Unknown, ShaderResourceViewDimension.Buffer, 0, 0, StructCount, 0);
            UAV = DXUtility.CreateUnorderedAccessView(device, Buffer, Format.Unknown, UnorderedAccessViewDimension.Buffer, 0, StructCount, 0, 0);
        }
        public void Dispose()
        {
            if (UAV != null)
            {
                UAV.Dispose();
                UAV = null;
            }
            if (SRV != null)
            {
                SRV.Dispose();
                SRV = null;
            }
            if (Buffer != null)
            {
                Buffer.Dispose();
                Buffer = null;
            }
        }
    }


    public class GpuTexture //texture and render targets (depth, MS).
    {
        public ID3D11Texture2D Texture;
        public ID3D11Texture2D TextureMS;
        public ID3D11Texture2D Depth;
        public ID3D11Texture2D DepthMS;
        public ID3D11RenderTargetView RTV;
        public ID3D11DepthStencilView DSV;
        public ID3D11RenderTargetView MSRTV;
        public ID3D11DepthStencilView MSDSV;
        public ID3D11ShaderResourceView SRV;
        //public ID3D11ShaderResourceView DepthSRV; //possibly causing crash on DX10 hardware when multisampled
        public int VramUsage;
        public bool Multisampled;
        public bool UseDepth;

        public void Init(ID3D11Device device, int w, int h, Format f, int sc, int sq, bool depth, Format df)
        {
            VramUsage = 0;
            Multisampled = (sc > 1);
            UseDepth = depth;
            ResourceUsage u = ResourceUsage.Default;
            BindFlags b = BindFlags.RenderTarget | BindFlags.ShaderResource;
            RenderTargetViewDimension rtvd = RenderTargetViewDimension.Texture2D;
            ShaderResourceViewDimension srvd = ShaderResourceViewDimension.Texture2D;// D3D11_SRV_DIMENSION_TEXTURE2D;
            int fs = DXUtility.ElementSize(f);
            int wh = w * h;
            BindFlags db = BindFlags.DepthStencil;// | BindFlags.ShaderResource;// D3D11_BIND_DEPTH_STENCIL;
            DepthStencilViewDimension dsvd = DepthStencilViewDimension.Texture2D;
            Format dtexf = GetDepthTexFormat(df);
            Format dsrvf = GetDepthSrvFormat(df);

            Texture = DXUtility.CreateTexture2D(device, w, h, 1, 1, f, 1, 0, u, b, 0, 0);
            RTV = DXUtility.CreateRenderTargetView(device, Texture, f, rtvd, 0, 0, 0);
            SRV = DXUtility.CreateShaderResourceView(device, Texture, f, srvd, 1, 0, 0, 0);
            VramUsage += (wh * fs);

            if (Multisampled)
            {
                b = BindFlags.RenderTarget;
                rtvd = RenderTargetViewDimension.Texture2DMultisampled;
                dsvd = DepthStencilViewDimension.Texture2DMultisampled;
                //srvd = ShaderResourceViewDimension.Texture2DMultisampled;

                TextureMS = DXUtility.CreateTexture2D(device, w, h, 1, 1, f, sc, sq, u, b, 0, 0);
                MSRTV = DXUtility.CreateRenderTargetView(device, TextureMS, f, rtvd, 0, 0, 0);
                VramUsage += (wh * fs) * sc;

                if (depth)
                {
                    DepthMS = DXUtility.CreateTexture2D(device, w, h, 1, 1, dtexf, sc, sq, u, db, 0, 0);
                    MSDSV = DXUtility.CreateDepthStencilView(device, DepthMS, df, dsvd);
                    //DepthSRV = DXUtility.CreateShaderResourceView(device, DepthMS, dsrvf, srvd, 1, 0, 0, 0);
                    VramUsage += (wh * DXUtility.ElementSize(df)) * sc;
                }
            }
            else
            {
                if (depth)
                {
                    Depth = DXUtility.CreateTexture2D(device, w, h, 1, 1, dtexf, sc, sq, u, db, 0, 0);
                    DSV = DXUtility.CreateDepthStencilView(device, Depth, df, dsvd);
                    //DepthSRV = DXUtility.CreateShaderResourceView(device, Depth, dsrvf, srvd, 1, 0, 0, 0);
                    VramUsage += (wh * DXUtility.ElementSize(df));
                }
            }
        }
        public void Dispose()
        {
            if (SRV != null)
            {
                SRV.Dispose();
                SRV = null;
            }
            if (MSDSV != null)
            {
                MSDSV.Dispose();
                MSDSV = null;
            }
            if (MSRTV != null)
            {
                MSRTV.Dispose();
                MSRTV = null;
            }
            if (DSV != null)
            {
                DSV.Dispose();
                DSV = null;
            }
            if (RTV != null)
            {
                RTV.Dispose();
                RTV = null;
            }
            if (DepthMS != null)
            {
                DepthMS.Dispose();
                DepthMS = null;
            }
            if (Depth != null)
            {
                Depth.Dispose();
                Depth = null;
            }
            if (TextureMS != null)
            {
                TextureMS.Dispose();
                TextureMS = null;
            }
            if (Texture != null)
            {
                Texture.Dispose();
                Texture = null;
            }
        }
        public GpuTexture(ID3D11Device device, int w, int h, Format f, int sc, int sq, bool depth, Format df)
        {
            Init(device, w, h, f, sc, sq, depth, df);
        }
        public GpuTexture(ID3D11Device device, int w, int h, Format f, int sc, int sq)
        {
            Init(device, w, h, f, sc, sq, false, Format.Unknown);
        }
        public GpuTexture(ID3D11Device device, int w, int h, Format f)
        {
            Init(device, w, h, f, 1, 0, false, Format.Unknown);
        }

        public void Clear(ID3D11DeviceContext context, Color4 colour)
        {
            if (Multisampled)
            {
                context.ClearRenderTargetView(MSRTV, colour.ToVortice());
                if (UseDepth)
                {
                    context.ClearDepthStencilView(MSDSV, DepthStencilClearFlags.Depth, 0.0f, 0);
                }
            }
            else
            {
                context.ClearRenderTargetView(RTV, colour.ToVortice());
                if (UseDepth)
                {
                    context.ClearDepthStencilView(DSV, DepthStencilClearFlags.Depth, 0.0f, 0);
                }
            }
        }

        public void ClearDepth(ID3D11DeviceContext context)
        {
            if (!UseDepth) return;
            if (Multisampled)
            {
                context.ClearDepthStencilView(MSDSV, DepthStencilClearFlags.Depth, 0.0f, 0);
            }
            else
            {
                context.ClearDepthStencilView(DSV, DepthStencilClearFlags.Depth, 0.0f, 0);
            }
        }

        public void SetRenderTarget(ID3D11DeviceContext context)
        {
            if (Multisampled)
            {
                context.OMSetRenderTargets(MSRTV, UseDepth ? MSDSV : null);
            }
            else
            {
                context.OMSetRenderTargets(RTV, UseDepth ? DSV : null);
            }
        }



        public static Format GetDepthTexFormat(Format df)
        {
            Format dtexf = Format.R32_Typeless;
            switch (df)
            {
                case Format.D16_UNorm:
                    dtexf = Format.R16_Typeless;
                    break;
                case Format.D24_UNorm_S8_UInt:
                    dtexf = Format.R24G8_Typeless;
                    break;
                case Format.D32_Float:
                    dtexf = Format.R32_Typeless;
                    break;
                case Format.D32_Float_S8X24_UInt:
                    dtexf = Format.R32G8X24_Typeless;//is this right? who uses this anyway??
                    break;
            }
            return dtexf;
        }
        public static Format GetDepthSrvFormat(Format df)
        {
            Format dsrvf = Format.R32_Float;
            switch (df)
            {
                case Format.D16_UNorm:
                    dsrvf = Format.R16_UNorm;
                    break;
                case Format.D24_UNorm_S8_UInt:
                    dsrvf = Format.R24_UNorm_X8_Typeless;
                    break;
                case Format.D32_Float:
                    dsrvf = Format.R32_Float;
                    break;
                case Format.D32_Float_S8X24_UInt:
                    dsrvf = Format.R32_Float_X8X24_Typeless;
                    break;
            }
            return dsrvf;
        }

    }


    public class GpuMultiTexture //multiple texture and render targets (depth).
    {
        public ID3D11Texture2D[] Textures;
        public ID3D11Texture2D Depth;
        public ID3D11RenderTargetView[] RTVs;
        public ID3D11DepthStencilView DSV;
        public ID3D11ShaderResourceView[] SRVs;
        public ID3D11ShaderResourceView DepthSRV;
        public int VramUsage;
        public bool UseDepth;
        public int Count;
        public bool Multisampled;
        public int MultisampleCount;

        public void Init(ID3D11Device device, int w, int h, int count, Format f, bool depth, Format df, int multisamplecount)
        {
            Count = count;
            VramUsage = 0;
            UseDepth = depth;
            MultisampleCount = multisamplecount;
            Multisampled = (multisamplecount > 1);
            ResourceUsage u = ResourceUsage.Default;
            BindFlags b = BindFlags.RenderTarget | BindFlags.ShaderResource;
            int fs = DXUtility.ElementSize(f);
            int wh = w * h;
            BindFlags db = BindFlags.DepthStencil | BindFlags.ShaderResource;// D3D11_BIND_DEPTH_STENCIL;
            RenderTargetViewDimension rtvd = RenderTargetViewDimension.Texture2D;
            ShaderResourceViewDimension srvd = ShaderResourceViewDimension.Texture2D;// D3D11_SRV_DIMENSION_TEXTURE2D;
            DepthStencilViewDimension dsvd = DepthStencilViewDimension.Texture2D;

            if (Multisampled)
            {
                rtvd = RenderTargetViewDimension.Texture2DMultisampled;
                srvd = ShaderResourceViewDimension.Texture2DMultisampled;
                dsvd = DepthStencilViewDimension.Texture2DMultisampled;
            }

            Textures = new ID3D11Texture2D[count];
            RTVs = new ID3D11RenderTargetView[count];
            SRVs = new ID3D11ShaderResourceView[count];

            for (int i = 0; i < count; i++)
            {
                Textures[i] = DXUtility.CreateTexture2D(device, w, h, 1, 1, f, multisamplecount, 0, u, b, 0, 0);
                RTVs[i] = DXUtility.CreateRenderTargetView(device, Textures[i], f, rtvd, 0, 0, 0);
                SRVs[i] = DXUtility.CreateShaderResourceView(device, Textures[i], f, srvd, 1, 0, 0, 0);
                VramUsage += (wh * fs) * multisamplecount;
            }
            if (depth)
            {
                Format dtexf = GpuTexture.GetDepthTexFormat(df);
                Format dsrvf = GpuTexture.GetDepthSrvFormat(df);
                Depth = DXUtility.CreateTexture2D(device, w, h, 1, 1, dtexf, multisamplecount, 0, u, db, 0, 0);
                DSV = DXUtility.CreateDepthStencilView(device, Depth, df, dsvd);
                DepthSRV = DXUtility.CreateShaderResourceView(device, Depth, dsrvf, srvd, 1, 0, 0, 0);
                VramUsage += (wh * DXUtility.ElementSize(df)) * multisamplecount;
            }
        }
        public void Dispose()
        {
            for (int i = 0; i < Count; i++)
            {
                SRVs[i].Dispose();
                RTVs[i].Dispose();
                Textures[i].Dispose();
            }
            SRVs = null;
            RTVs = null;
            Textures = null;

            if (DSV != null)
            {
                DSV.Dispose();
                DSV = null;
            }
            if (DepthSRV != null)
            {
                DepthSRV.Dispose();
                DepthSRV = null;
            }
            if (Depth != null)
            {
                Depth.Dispose();
                Depth = null;
            }
        }
        public GpuMultiTexture(ID3D11Device device, int w, int h, int count, Format f, bool depth, Format df, int msc = 1)
        {
            Init(device, w, h, count, f, depth, df, msc);
        }
        public GpuMultiTexture(ID3D11Device device, int w, int h, int count, Format f, int msc = 1)
        {
            Init(device, w, h, count, f, false, Format.Unknown, msc);
        }

        public void Clear(ID3D11DeviceContext context, Color4 colour)
        {
            for (int i = 0; i < Count; i++)
            {
                context.ClearRenderTargetView(RTVs[i], colour.ToVortice());
            }
            if (UseDepth)
            {
                context.ClearDepthStencilView(DSV, DepthStencilClearFlags.Depth, 0.0f, 0);
            }
        }

        public void ClearDepth(ID3D11DeviceContext context)
        {
            if (!UseDepth) return;
            context.ClearDepthStencilView(DSV, DepthStencilClearFlags.Depth, 0.0f, 0);
        }

        public void SetRenderTargets(ID3D11DeviceContext context)
        {
            context.OMSetRenderTargets(RTVs, UseDepth ? DSV : null);
        }

    }

}
