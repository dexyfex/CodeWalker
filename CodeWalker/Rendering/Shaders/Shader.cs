using CodeWalker.GameFiles;
using CodeWalker.Mathematics;
using System.Numerics;
using Vortice.Direct3D11;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using MapFlags = Vortice.Direct3D11.MapFlags;
using CodeWalker.World;

namespace CodeWalker.Rendering
{
    public abstract class Shader
    {

        public abstract void SetShader(ID3D11DeviceContext context);
        public abstract bool SetInputLayout(ID3D11DeviceContext context, VertexType type);
        public abstract void SetSceneVars(ID3D11DeviceContext context, Camera camera, Shadowmap shadowmap, ShaderGlobalLights lights);
        public abstract void SetEntityVars(ID3D11DeviceContext context, ref RenderableInst rend);
        public abstract void SetModelVars(ID3D11DeviceContext context, RenderableModel model);
        public abstract void SetGeomVars(ID3D11DeviceContext context, RenderableGeometry geom);
        public abstract void UnbindResources(ID3D11DeviceContext context);

        //public abstract void Dispose();

    }
}
