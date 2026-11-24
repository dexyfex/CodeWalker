using System;
using Vortice.D3DCompiler;
using Vortice.Direct3D11.Shader;

namespace CodeWalker.GameFiles
{

    public static class FxcParser
    {

        public static unsafe bool ParseShader(FxcShader shader)
        {
            try
            {
                using (var reflection = Compiler.Reflect<ID3D11ShaderReflection>(shader.ByteCode))
                {
                    var description = reflection.Description;
                    switch (description.Type)
                    {
                        case ShaderVersionType.VertexShader:
                        case ShaderVersionType.PixelShader:
                        case ShaderVersionType.GeometryShader:
                            //VersionMajor = br.ReadByte();//4,5 //appears to be shader model version
                            //VersionMinor = br.ReadByte(); //perhaps shader minor version
                            break;
                        default:
                            shader.VersionMajor = (byte)description.Major;
                            shader.VersionMinor = (byte)description.Minor;
                            break;
                    }
                }

                fixed (byte* bytecode = shader.ByteCode)
                {
                    using var disassembly = Compiler.Disassemble((IntPtr)bytecode, (nuint)shader.ByteCode.Length, DisasmFlags.None, null);
                    shader.Disassembly = disassembly.AsString();
                }

            }
            catch (Exception ex)
            {
                shader.LastError += ex.ToString() + "\r\n";
                return false;
            }

            return true;
        }

    }

}
