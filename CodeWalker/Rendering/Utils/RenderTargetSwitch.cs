using Viewport = Vortice.Mathematics.Viewport;
using CodeWalker.Mathematics;
using System.Numerics;
using Vortice.Direct3D11;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace CodeWalker.Rendering
{
    public class RenderTargetSwitch
    {

        ID3D11RenderTargetView[] OrigRenderTargetViewArr;
        ID3D11DepthStencilView OrigDepthStencilView;
        ID3D11RasterizerState OrigRasterizerState;
        Viewport[] OrigViewports;
        bool IsReset = true;
        //bool ResetOnDestroy = false;
        int RenderTargetCount = 1;


        public void Dispose()
        {
            if (OrigRenderTargetViewArr != null)
            {
                for (int i = 0; i < RenderTargetCount; i++)
                {
                    if (OrigRenderTargetViewArr[i] != null)
                    {
                        OrigRenderTargetViewArr[i].Dispose();
                    }
                }
                OrigRenderTargetViewArr = null;
            }
            if (OrigDepthStencilView != null)
            {
                OrigDepthStencilView.Dispose();
                OrigDepthStencilView = null;
            }
            if (OrigRasterizerState != null)
            {
                OrigRasterizerState.Dispose();
                OrigRasterizerState = null;
            }
        }

        public void Set(ID3D11DeviceContext context)
        {
            Dispose();

            OrigRenderTargetViewArr = new ID3D11RenderTargetView[RenderTargetCount];
            context.OMGetRenderTargets((uint)RenderTargetCount, OrigRenderTargetViewArr, out OrigDepthStencilView);
            OrigViewports = context.RSGetViewports<Viewport>().ToArray();
            OrigRasterizerState = context.RSGetState();

            //OrigRenderTargetViewArr = new ID3D11RenderTargetView[RenderTargetCount];
            //uint origNumViewports = 1;
            //dc->OMGetRenderTargets(RenderTargetCount, OrigRenderTargetViewArr, &OrigDepthStencilView);
            //dc->RSGetViewports(&origNumViewports, &OrigViewport);
            //dc->RSGetState(&OrigRasterizerState);

            IsReset = false;
        }
        public void Reset(ID3D11DeviceContext context)
        {
            if (IsReset) return;

            context.OMSetRenderTargets(OrigRenderTargetViewArr, OrigDepthStencilView);
            context.RSSetState(OrigRasterizerState);
            context.RSSetViewports(OrigViewports);

            //auto dc = DXManager::GetDeviceContext();
            //dc->OMSetRenderTargets(RenderTargetCount, OrigRenderTargetViewArr, OrigDepthStencilView);
            //dc->RSSetState(OrigRasterizerState);
            //dc->RSSetViewports(1, &OrigViewport);

            IsReset = true;

            Dispose();
        }



    };
}
