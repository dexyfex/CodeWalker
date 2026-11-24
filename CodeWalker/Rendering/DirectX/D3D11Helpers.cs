using System;
using System.Runtime.CompilerServices;
using CodeWalker.Mathematics;
using Vortice.Direct3D11;

namespace CodeWalker.Rendering
{
    /// <summary>A vertex buffer with the stride and offset it's bound with.</summary>
    public struct VertexBufferBinding(ID3D11Buffer buffer, int stride, int offset)
    {
        public ID3D11Buffer Buffer = buffer;
        public int Stride = stride;
        public int Offset = offset;
    }

    public static class D3D11Helpers
    {
        extension(ID3D11DeviceContext context)
        {
            public void IASetVertexBuffer(int slot, in VertexBufferBinding binding)
                => context.IASetVertexBuffer((uint)slot, binding.Buffer, (uint)binding.Stride, (uint)binding.Offset);
        }

        extension(MappedSubresource mapped)
        {
            public unsafe void Write<T>(in T value) where T : unmanaged
                => Unsafe.WriteUnaligned((void*)mapped.DataPointer, value);

            public unsafe void Write<T>(ReadOnlySpan<T> values) where T : unmanaged
                => values.CopyTo(new Span<T>((void*)mapped.DataPointer, values.Length));
        }

        // The colour types Vortice's API takes. Both have the same layout as ours.
        extension(Color4 value)
        {
            public Vortice.Mathematics.Color4 ToVortice() => Unsafe.BitCast<Color4, Vortice.Mathematics.Color4>(value);
        }

        extension(Color value)
        {
            public Vortice.Mathematics.Color4 ToVortice() => value.ToColor4().ToVortice();
        }
    }
}
