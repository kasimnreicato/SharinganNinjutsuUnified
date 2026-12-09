using System;
using System.Collections.Generic;
using UnityEngine;

namespace NinjutsuSystem.Visuals215
{
    internal sealed class FlowMeshUpload225
    {
        int[] tags=Array.Empty<int>(),remap=Array.Empty<int>();int generation;
        readonly List<Vector3> vertices=new List<Vector3>();readonly List<Color> colors=new List<Color>();readonly List<Vector2> uv=new List<Vector2>();readonly List<int> indices=new List<int>();
        internal int InputVertices{get;private set;}internal int UploadedVertices=>vertices.Count;
        internal void Upload(Mesh mesh,List<Vector3> input,List<Color> inputColors,List<Vector2> inputUv,List<int> triangles)
        {
            InputVertices=input.Count;
            if(tags.Length<input.Count){int capacity=Math.Max(input.Count,tags.Length*2);tags=new int[capacity];remap=new int[capacity];generation=0;}
            if(generation==int.MaxValue){Array.Clear(tags,0,tags.Length);generation=0;}generation++;
            vertices.Clear();colors.Clear();uv.Clear();indices.Clear();
            // Preserve the complete triangle stream, including transparent edge
            // vertices and separate vertices with different colors. Unreferenced
            // lattice points are simulation data, not required GPU vertices.
            for(int j=0;j<triangles.Count;j++)
            {
                int old=triangles[j];
                if(tags[old]!=generation){tags[old]=generation;remap[old]=vertices.Count;vertices.Add(input[old]);colors.Add(inputColors[old]);uv.Add(inputUv[old]);}
                indices.Add(remap[old]);
            }
            mesh.Clear();mesh.SetVertices(vertices);mesh.SetColors(colors);mesh.SetUVs(0,uv);mesh.SetTriangles(indices,0);mesh.RecalculateBounds();
        }
    }
}
