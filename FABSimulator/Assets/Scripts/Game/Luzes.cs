using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace FABSim.Game
{
    // Luzes como pontos sempre voltados para a camera, visiveis a grande distancia.
    public sealed class Luzes
    {
        static Material material;
        readonly List<Vector3> pos = new List<Vector3>(), dirs = new List<Vector3>();
        readonly List<Vector2> cantos = new List<Vector2>(), tams = new List<Vector2>();
        readonly List<Color> cores = new List<Color>();
        readonly List<int> tris = new List<int>();

        public float Ganho = 1;
        public int Total => pos.Count / 4;

        // modo: 0 fixa; positivo = PAPI (angulo de troca, rad); negativo = lampejo (fase).
        public void Add(Vector3 p, Color cor, float metros, float pixels, Vector3 dir = default, float modo = 0)
        {
            cor *= Ganho;
            cor.a = modo;
            int v = pos.Count;
            for (int k = 0; k < 4; k++)
            {
                pos.Add(p); cores.Add(cor); dirs.Add(dir);
                cantos.Add(new Vector2(k % 2 * 2 - 1, k / 2 * 2 - 1)); tams.Add(new Vector2(metros, pixels));
            }
            tris.Add(v); tris.Add(v + 2); tris.Add(v + 1); tris.Add(v + 1); tris.Add(v + 2); tris.Add(v + 3);
        }

        public GameObject Criar(string nome, Transform pai)
        {
            var go = new GameObject(nome);
            go.transform.SetParent(pai, false);
            var mesh = new Mesh { indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(pos); mesh.SetColors(cores); mesh.SetUVs(0, cantos); mesh.SetUVs(1, tams); mesh.SetUVs(2, dirs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            if (material == null) material = new Material(Resources.Load<Shader>("FabLuzes"));
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }
    }
}
