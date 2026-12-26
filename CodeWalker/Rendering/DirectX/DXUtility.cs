using Vortice.Direct3D11;
using Vortice.DXGI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MapFlags = Vortice.Direct3D11.MapFlags;
using CodeWalker.Mathematics;
using Vortice.Direct3D;

namespace CodeWalker.Rendering
{
    public static class DXUtility
    {

        public static ID3D11Buffer CreateBuffer(ID3D11Device device, int size, ResourceUsage usage, BindFlags bindFlags, CpuAccessFlags cpuAccessFlags, ResourceOptionFlags miscFlags, int structByteStride)
        {
            BufferDescription desc = new BufferDescription();
            desc.ByteWidth = (uint)size;
	        desc.Usage = usage;
	        desc.BindFlags = bindFlags;
            desc.CPUAccessFlags = cpuAccessFlags;
            desc.MiscFlags = miscFlags;
            desc.StructureByteStride = (uint)structByteStride;

            ID3D11Buffer b = device.CreateBuffer(desc);

            //D3D11_SUBRESOURCE_DATA srd;
            //srd.pSysMem = data;
            //ComPtr<ID3D11Buffer> b;

            //Try(DXManager::GetDevice()->CreateBuffer(&desc, data != nullptr? &srd : nullptr, &b), name);
            //DXManager::AddVramUsage(size);
            return b;
        }


        public static ID3D11Texture2D CreateTexture2D(ID3D11Device device, int width, int height, int mipLevels, int arraySize, Format format, int sampleCount, int sampleQuality, ResourceUsage usage, BindFlags bindFlags, CpuAccessFlags cpuAccessFlags, ResourceOptionFlags miscFlags)
        {
            Texture2DDescription td = new Texture2DDescription();
            td.Width = (uint)width;
            td.Height = (uint)height;
            td.MipLevels = (uint)mipLevels;
            td.ArraySize = (uint)arraySize;
            td.Format = format;
            td.SampleDescription = new SampleDescription((uint)sampleCount, (uint)sampleQuality);
            td.Usage = usage;
            td.BindFlags = bindFlags;
            td.CPUAccessFlags = cpuAccessFlags;
            td.MiscFlags = miscFlags;
            ID3D11Texture2D t = device.CreateTexture2D(td);
            return t;
        }
        //static ComPtr<ID3D11Texture2D> CreateTexture2D(UINT width, UINT height, UINT mipLevels, UINT arraySize, DXGI_FORMAT format, UINT sampleCount, UINT sampleQuality, D3D11_USAGE usage, UINT bindFlags, UINT cpuAccessFlags, UINT miscFlags, const void* data, const string& name)
        //{
        //    D3D11_TEXTURE2D_DESC td;
        //    td.Width = width;
        //    td.Height = height;
        //    td.MipLevels = mipLevels;
        //    td.ArraySize = arraySize;
        //    td.Format = format;
        //    td.SampleDesc.Count = sampleCount;
        //    td.SampleDesc.Quality = sampleQuality;
        //    td.Usage = usage;
        //    td.BindFlags = bindFlags;
        //    td.CPUAccessFlags = cpuAccessFlags;
        //    td.MiscFlags = miscFlags;
        //    D3D11_SUBRESOURCE_DATA srd;
        //    srd.pSysMem = data;
        //    srd.SysMemPitch = 1;
        //    srd.SysMemSlicePitch = 0;
        //    ComPtr<ID3D11Texture2D> t;
        //    Try(DXManager::GetDevice()->CreateTexture2D(&td, data != nullptr ? &srd : nullptr, &t), name);
        //    DXManager::AddVramUsage(ElementSize(format) * width * height * arraySize);
        //    return t;
        //}


        public static ID3D11SamplerState CreateSamplerState(ID3D11Device device, TextureAddressMode addressU, TextureAddressMode addressV, TextureAddressMode addressW, Color4 border, ComparisonFunction comparisonFunc, Filter filter, int maxAnisotropy, float maxLOD, float minLOD, float mipLODBias)
        {
            SamplerDescription smpDesc = new SamplerDescription();
            smpDesc.AddressU = addressU;
            smpDesc.AddressV = addressV;
            smpDesc.AddressW = addressW;
            smpDesc.BorderColor = border.ToVortice();
            smpDesc.ComparisonFunc = comparisonFunc;
            smpDesc.Filter = filter;
            smpDesc.MaxAnisotropy = (uint)maxAnisotropy;
            smpDesc.MaxLOD = maxLOD;
            smpDesc.MinLOD = minLOD;
            smpDesc.MipLODBias = mipLODBias;
            ID3D11SamplerState smp = device.CreateSamplerState(smpDesc);
            return smp;
        }
        public static ID3D11SamplerState CreateSamplerState(ID3D11Device device, TextureAddressMode address, Color4 border, ComparisonFunction comparisonFunc, Filter filter, int maxAnisotropy, float maxLOD, float minLOD, float mipLODBias)
        {
            return CreateSamplerState(device, address, address, address, border, comparisonFunc, filter, maxAnisotropy, maxLOD, minLOD, mipLODBias);
        }

        public static ID3D11ShaderResourceView CreateShaderResourceView(ID3D11Device device, ID3D11Resource resource, Format format, ShaderResourceViewDimension viewDimension, int mipLevels, int mostDetailedMip, int arraySize, int firstArraySlice)
        {
            ShaderResourceViewDescription srvd = new ShaderResourceViewDescription();
            srvd.Format = format;
            srvd.ViewDimension = viewDimension;
            switch (viewDimension)
            {
                case ShaderResourceViewDimension.Buffer://  D3D11_SRV_DIMENSION_BUFFER:
                    srvd.Buffer.ElementOffset = (uint)mipLevels;
                    srvd.Buffer.ElementWidth = (uint)ElementSize(format);
                    srvd.Buffer.NumElements = (uint)arraySize;
                    srvd.Buffer.FirstElement = (uint)firstArraySlice;
                    break;
                case ShaderResourceViewDimension.Texture2D:// D3D11_SRV_DIMENSION_TEXTURE2D:
                    srvd.Texture2D.MipLevels = (uint)mipLevels;
                    srvd.Texture2D.MostDetailedMip = (uint)mostDetailedMip;
                    break;
                case ShaderResourceViewDimension.Texture2DArray:// D3D11_SRV_DIMENSION_TEXTURE2DARRAY:
                    srvd.Texture2DArray.MipLevels = (uint)mipLevels;
                    srvd.Texture2DArray.MostDetailedMip = (uint)mostDetailedMip;
                    srvd.Texture2DArray.ArraySize = (uint)arraySize;
                    srvd.Texture2DArray.FirstArraySlice = (uint)firstArraySlice;
                    break;
                case ShaderResourceViewDimension.TextureCube:// D3D11_SRV_DIMENSION_TEXTURECUBE:
                    srvd.TextureCube.MipLevels = (uint)mipLevels;
                    srvd.TextureCube.MostDetailedMip = (uint)mostDetailedMip;
                    break;
                case ShaderResourceViewDimension.Texture3D:// D3D11_SRV_DIMENSION_TEXTURE3D:
                    srvd.Texture3D.MipLevels = (uint)mipLevels;
                    srvd.Texture3D.MostDetailedMip = (uint)mostDetailedMip;
                    break;
                case ShaderResourceViewDimension.Texture2DMultisampled:
                case ShaderResourceViewDimension.Texture2DMultisampledArray:
                    //nothing to do here
                    break;
                default:
                    throw new Exception(); //not implemented....
            }
            ID3D11ShaderResourceView srv = device.CreateShaderResourceView(resource, srvd);
            return srv;
        }

        public static ID3D11UnorderedAccessView CreateUnorderedAccessView(ID3D11Device device, ID3D11Resource resource, Format format, UnorderedAccessViewDimension viewDimension, int firstElement, int numElements, BufferUnorderedAccessViewFlags flags, int mipSlice)
        {
            UnorderedAccessViewDescription uavd = new UnorderedAccessViewDescription();
            uavd.Format = format;
            uavd.ViewDimension = viewDimension;

            switch(viewDimension) 
            {
            case UnorderedAccessViewDimension.Texture1D:
                uavd.Texture1D.MipSlice = (uint)mipSlice;
                break;
            case UnorderedAccessViewDimension.Texture1DArray:
                uavd.Texture1DArray.MipSlice = (uint)mipSlice;
                uavd.Texture1DArray.ArraySize = (uint)numElements;
                uavd.Texture1DArray.FirstArraySlice = (uint)firstElement;
                break;
            case UnorderedAccessViewDimension.Texture2D:
                uavd.Texture2D.MipSlice = (uint)mipSlice;
                break;
            case UnorderedAccessViewDimension.Texture2DArray:
                uavd.Texture2DArray.MipSlice = (uint)mipSlice;
                uavd.Texture2DArray.ArraySize = (uint)numElements;
                uavd.Texture2DArray.FirstArraySlice = (uint)firstElement;
                break;
            case UnorderedAccessViewDimension.Texture3D:
                uavd.Texture3D.MipSlice = (uint)mipSlice;
                uavd.Texture3D.WSize = (uint)numElements;
                uavd.Texture3D.FirstWSlice = (uint)firstElement;
                break;
            case UnorderedAccessViewDimension.Buffer:
                uavd.Buffer.NumElements = (uint)numElements;
                uavd.Buffer.FirstElement = (uint)firstElement;
                uavd.Buffer.Flags = flags;
                break;
            case UnorderedAccessViewDimension.Unknown:
            default:
                return null;
            }
            var uav = device.CreateUnorderedAccessView(resource, uavd);
            return uav;
        }


        public static ID3D11RenderTargetView CreateRenderTargetView(ID3D11Device device, ID3D11Resource renderTarget, Format format, RenderTargetViewDimension viewDimension, int mipSlice, int arraySize, int firstArraySlice)
        {
            ID3D11RenderTargetView rtv;
            RenderTargetViewDescription rtvd = new RenderTargetViewDescription();
            rtvd.Format = format;
            rtvd.ViewDimension = viewDimension;
            switch(viewDimension) 
            {
                case RenderTargetViewDimension.Buffer:// D3D11_RTV_DIMENSION_BUFFER:
                    rtvd.Buffer.ElementOffset = (uint)mipSlice;
                    rtvd.Buffer.ElementWidth = (uint)(arraySize* ElementSize(format));// arraySize; //assume square buffer... is this the width?
                    rtvd.Buffer.FirstElement = (uint)(0*ElementSize(format));//firstArraySlice;
                    rtvd.Buffer.NumElements = (uint)arraySize;//*arraySize*ElementSize(format); //does this represent the height??
                    break;
                case RenderTargetViewDimension.Texture2D:// D3D11_RTV_DIMENSION_TEXTURE2D:
                    rtvd.Texture2D.MipSlice = (uint)mipSlice;
                    break;
                case RenderTargetViewDimension.Texture2DArray:// D3D11_RTV_DIMENSION_TEXTURE2DARRAY:
                    rtvd.Texture2DArray.MipSlice = (uint)mipSlice;
                    rtvd.Texture2DArray.ArraySize = (uint)arraySize;
                    rtvd.Texture2DArray.FirstArraySlice = (uint)firstArraySlice;
                    break;
                case RenderTargetViewDimension.Texture2DMultisampled:// D3D11_RTV_DIMENSION_TEXTURE2DMS:
                    break;
                case RenderTargetViewDimension.Texture2DMultisampledArray:// D3D11_RTV_DIMENSION_TEXTURE2DMSARRAY:
                    rtvd.Texture2DMSArray.ArraySize = (uint)arraySize;
                    rtvd.Texture2DMSArray.FirstArraySlice = (uint)firstArraySlice;
                    break;
                case RenderTargetViewDimension.Texture3D:// D3D11_RTV_DIMENSION_TEXTURE3D:
                    rtvd.Texture3D.MipSlice = (uint)mipSlice;
                    rtvd.Texture3D.WSize = (uint)arraySize;
                    rtvd.Texture3D.FirstWSlice = (uint)firstArraySlice;
                    break;
            }
            rtv = device.CreateRenderTargetView(renderTarget, rtvd);
            return rtv;
        }


        public static ID3D11DepthStencilView CreateDepthStencilView(ID3D11Device device, ID3D11Texture2D depthStencil, Format format, DepthStencilViewDimension viewDimension)
        {
            DepthStencilViewDescription dsvd = new DepthStencilViewDescription();
            dsvd.Format = format;
            dsvd.Flags = 0;
            dsvd.ViewDimension = viewDimension;
            dsvd.Texture2D.MipSlice = 0;
            ID3D11DepthStencilView dsv = device.CreateDepthStencilView(depthStencil, dsvd);
            return dsv;
        }
        public static ID3D11DepthStencilView CreateDepthStencilView(ID3D11Device device, ID3D11Texture2D depthStencil, Format format, int arraySlice)
        {
            DepthStencilViewDescription dsvd = new DepthStencilViewDescription();
            dsvd.Format = format;
            dsvd.Flags = 0;
            dsvd.ViewDimension = DepthStencilViewDimension.Texture2DArray;// D3D11_DSV_DIMENSION_TEXTURE2DARRAY;
            dsvd.Texture2DArray.ArraySize = 1;
            dsvd.Texture2DArray.FirstArraySlice = (uint)arraySlice;
            dsvd.Texture2DArray.MipSlice = 0;
            ID3D11DepthStencilView dsv = device.CreateDepthStencilView(depthStencil, dsvd);
            return dsv;
        }


        public static ID3D11DepthStencilState CreateDepthStencilState(ID3D11Device device, bool depthEnable, DepthWriteMask writeMask, ComparisonFunction func, bool stencilEnable, byte stencilReadMask, byte stencilWriteMask, DepthStencilOperationDescription frontFace, DepthStencilOperationDescription backFace)
        {
            DepthStencilDescription dsd;
            dsd.DepthEnable = depthEnable;
            dsd.DepthWriteMask = writeMask;
            dsd.DepthFunc = func;
            dsd.StencilEnable = stencilEnable;
            dsd.StencilReadMask = stencilReadMask;
            dsd.StencilWriteMask = stencilWriteMask;
            dsd.FrontFace = frontFace;
            dsd.BackFace = backFace;
            ID3D11DepthStencilState s = device.CreateDepthStencilState(dsd);
            return s;
        }
        public static ID3D11DepthStencilState CreateDepthStencilState(ID3D11Device device, bool depthEnable, DepthWriteMask writeMask)
        {
            DepthStencilOperationDescription frontFace = new DepthStencilOperationDescription();
            DepthStencilOperationDescription backFace = new DepthStencilOperationDescription();
            bool stencil = false;//depthEnable;
            byte rm = 0;
            byte wm = 0;
            if (stencil)
            {
                rm = 0xFF;
                wm = 0xFF;
                // Stencil operations if pixel is front-facing
                frontFace.StencilFailOp = StencilOperation.Keep;// D3D11_STENCIL_OP_KEEP;
                frontFace.StencilDepthFailOp = StencilOperation.Increment;// D3D11_STENCIL_OP_INCR;
                frontFace.StencilPassOp = StencilOperation.Keep;// D3D11_STENCIL_OP_KEEP;
                frontFace.StencilFunc = ComparisonFunction.Always;// D3D11_COMPARISON_ALWAYS;

                // Stencil operations if pixel is back-facing
                backFace.StencilFailOp = StencilOperation.Keep;// D3D11_STENCIL_OP_KEEP;
                backFace.StencilDepthFailOp = StencilOperation.Decrement;// D3D11_STENCIL_OP_DECR;
                backFace.StencilPassOp = StencilOperation.Keep;// D3D11_STENCIL_OP_KEEP;
                backFace.StencilFunc = ComparisonFunction.Always;// D3D11_COMPARISON_ALWAYS;
            }

            return CreateDepthStencilState(device, depthEnable, writeMask, ComparisonFunction.LessEqual, stencil, rm, wm, frontFace, backFace);
        }


        public static ID3D11RasterizerState CreateRasterizerState(ID3D11Device device, FillMode fillMode, CullMode cullMode, bool depthClipEnable, bool scissorEnable, bool multisampleEnable, int depthBias, float depthBiasClamp, float slopeScaledDepthBias)
        {
            RasterizerDescription drd = new RasterizerDescription();
            drd.FillMode = fillMode; //D3D11_FILL_MODE FillMode;
            drd.CullMode = cullMode;//D3D11_CULL_MODE CullMode;
            drd.FrontCounterClockwise = false; //BOOL FrontCounterClockwise;
            drd.DepthBias = depthBias; //INT DepthBias;
            drd.DepthBiasClamp = depthBiasClamp;//FLOAT DepthBiasClamp;
            drd.SlopeScaledDepthBias = slopeScaledDepthBias;//FLOAT SlopeScaledDepthBias;
            drd.DepthClipEnable = depthClipEnable;//BOOL DepthClipEnable;
            drd.ScissorEnable = scissorEnable;//BOOL ScissorEnable;
            drd.MultisampleEnable = multisampleEnable;//BOOL MultisampleEnable;
            drd.AntialiasedLineEnable = false;//BOOL AntialiasedLineEnable;        
            ID3D11RasterizerState rs = device.CreateRasterizerState(drd);
            return rs;
        }
        public static ID3D11RasterizerState CreateRasterizerState(ID3D11Device device, FillMode fillMode, CullMode cullMode, bool depthClipEnable, bool scissorEnable, bool multisampleEnable)
        {
            return CreateRasterizerState(device, fillMode, cullMode, depthClipEnable, scissorEnable, multisampleEnable, 0, 0.0f, 0.0f);
        }
        public static ID3D11RasterizerState CreateRasterizerState(ID3D11Device device, FillMode fillMode, CullMode cullMode, bool depthClipEnable, bool multisampleEnable)
        {
            return CreateRasterizerState(device, fillMode, cullMode, depthClipEnable, false, multisampleEnable);
        }
        public static ID3D11RasterizerState CreateRasterizerState(ID3D11Device device, bool depthClipEnable, bool multisampleEnable)
        {
            return CreateRasterizerState(device, FillMode.Solid, CullMode.Back, depthClipEnable, false, multisampleEnable);
        }

        public static ID3D11BlendState CreateBlendState(ID3D11Device device, bool blendEnable, BlendOperation op, Blend src, Blend dst, BlendOperation opAlpha, Blend srcAlpha, Blend dstAlpha, ColorWriteEnable writeMask)
        {
            BlendDescription bsd = new BlendDescription();
            //ZeroMemory(&bsd, sizeof(bsd));
            bsd.RenderTarget[0].BlendEnable = blendEnable;
            bsd.RenderTarget[0].BlendOperation = op;
            bsd.RenderTarget[0].SourceBlend = src;
            bsd.RenderTarget[0].DestinationBlend = dst;
            bsd.RenderTarget[0].BlendOperationAlpha = opAlpha;
            bsd.RenderTarget[0].SourceBlendAlpha = srcAlpha;
            bsd.RenderTarget[0].DestinationBlendAlpha = dstAlpha;
            bsd.RenderTarget[0].RenderTargetWriteMask = writeMask;
            ID3D11BlendState bs = device.CreateBlendState(bsd);
            return bs;
        }


        public static int ElementSize(Format format)
        {
            //FormatHelper.SizeOfInBytes?
            switch (format)
            {
                case Format.R32G32B32A32_Typeless:
                case Format.R32G32B32A32_Float:
                case Format.R32G32B32A32_UInt:
                case Format.R32G32B32A32_SInt:
                    return 16;

                case Format.R32G32B32_Typeless:
                case Format.R32G32B32_Float:
                case Format.R32G32B32_UInt:
                case Format.R32G32B32_SInt:
                    return 12;

                case Format.R16G16B16A16_Typeless:
                case Format.R16G16B16A16_Float:
                case Format.R16G16B16A16_UNorm:
                case Format.R16G16B16A16_UInt:
                case Format.R16G16B16A16_SNorm:
                case Format.R16G16B16A16_SInt:
                case Format.R32G32_Typeless:
                case Format.R32G32_Float:
                case Format.R32G32_UInt:
                case Format.R32G32_SInt:
                case Format.R32G8X24_Typeless:
                case Format.D32_Float_S8X24_UInt:
                case Format.R32_Float_X8X24_Typeless:
                case Format.X32_Typeless_G8X24_UInt:
                    return 8;

                case Format.R10G10B10A2_Typeless:
                case Format.R10G10B10A2_UNorm:
                case Format.R10G10B10A2_UInt:
                case Format.R11G11B10_Float:
                case Format.R8G8B8A8_Typeless:
                case Format.R8G8B8A8_UNorm:
                case Format.R8G8B8A8_UNorm_SRgb:
                case Format.R8G8B8A8_UInt:
                case Format.R8G8B8A8_SNorm:
                case Format.R8G8B8A8_SInt:
                case Format.R16G16_Typeless:
                case Format.R16G16_Float:
                case Format.R16G16_UNorm:
                case Format.R16G16_UInt:
                case Format.R16G16_SNorm:
                case Format.R16G16_SInt:
                case Format.R32_Typeless:
                case Format.D32_Float:
                case Format.R32_Float:
                case Format.R32_UInt:
                case Format.R32_SInt:
                case Format.R24G8_Typeless:
                case Format.D24_UNorm_S8_UInt:
                case Format.R24_UNorm_X8_Typeless:
                case Format.X24_Typeless_G8_UInt:
                case Format.B8G8R8A8_UNorm:
                case Format.B8G8R8X8_UNorm:
                    return 4;

                case Format.R8G8_Typeless:
                case Format.R8G8_UNorm:
                case Format.R8G8_UInt:
                case Format.R8G8_SNorm:
                case Format.R8G8_SInt:
                case Format.R16_Typeless:
                case Format.R16_Float:
                case Format.D16_UNorm:
                case Format.R16_UNorm:
                case Format.R16_UInt:
                case Format.R16_SNorm:
                case Format.R16_SInt:
                case Format.B5G6R5_UNorm:
                case Format.B5G5R5A1_UNorm:
                    return 2;

                case Format.R8_Typeless:
                case Format.R8_UNorm:
                case Format.R8_UInt:
                case Format.R8_SNorm:
                case Format.R8_SInt:
                case Format.A8_UNorm:
                    return 1;

                // Compressed format; http://msdn2.microsoft.com/en-us/library/bb694531(VS.85).aspx
                case Format.BC2_Typeless:
                case Format.BC2_UNorm:
                case Format.BC2_UNorm_SRgb:
                case Format.BC3_Typeless:
                case Format.BC3_UNorm:
                case Format.BC3_UNorm_SRgb:
                case Format.BC5_Typeless:
                case Format.BC5_UNorm:
                case Format.BC5_SNorm:
                    return 16;

                // Compressed format; http://msdn2.microsoft.com/en-us/library/bb694531(VS.85).aspx
                case Format.R1_UNorm:
                case Format.BC1_Typeless:
                case Format.BC1_UNorm:
                case Format.BC1_UNorm_SRgb:
                case Format.BC4_Typeless:
                case Format.BC4_UNorm:
                case Format.BC4_SNorm:
                    return 8;

                // Compressed format; http://msdn2.microsoft.com/en-us/library/bb694531(VS.85).aspx
                case Format.R9G9B9E5_SharedExp:
                    return 4;

                // These are compressed, but bit-size information is unclear.
                case Format.R8G8_B8G8_UNorm:
                case Format.G8R8_G8B8_UNorm:
                    return 4;

                case Format.Unknown:
                default:
                    return 0;
            }
        }




    }
}
