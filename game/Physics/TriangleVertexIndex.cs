/*
 * Jitter2 Physics Library
 * (c) Thorben Linneweber and contributors
 * SPDX-License-Identifier: MIT
 */

using System.Runtime.InteropServices;

namespace JitterDemo.Renderer;

[StructLayout(LayoutKind.Sequential)]
public struct TriangleVertexIndex
{
    public uint T1;
    public uint T2;
    public uint T3;

    public TriangleVertexIndex(uint t1, uint t2, uint t3)
    {
        T1 = t1;
        T2 = t2;
        T3 = t3;
    }

    public TriangleVertexIndex(int t1, int t2, int t3)
    {
        T1 = (uint)t1;
        T2 = (uint)t2;
        T3 = (uint)t3;
    }
}
