using System; using System.IO; using System.Linq; using UnityEditor; using UnityEngine;
public static class IconDump {
    public static void Run() {
        var a = Environment.GetCommandLineArgs(); var list = a[Array.IndexOf(a, "-dumpList") + 1].Split(';');
        var o = new System.Collections.Generic.List<string>();
        foreach (var p in list) {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(p); o.Add("== " + p + (pf ? "" : " MISSING")); if (!pf) continue;
            foreach (var r in pf.GetComponentsInChildren<Renderer>(true)) {
                var mf = r.GetComponent<MeshFilter>(); var mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : mf ? mf.sharedMesh : null;
                o.Add(string.Format("{0} | active {1} enabled {2} | {3} | mesh {4} v{5} | {6}", AnimationUtility.CalculateTransformPath(r.transform, pf.transform), r.gameObject.activeInHierarchy, r.enabled, r.GetType().Name, mesh ? mesh.name : "-", mesh ? mesh.vertexCount : 0, string.Join(",", r.sharedMaterials.Where(m => m).Select(m => m.name + "/" + (m.shader ? m.shader.name : "?")))));
            }
        }
        File.WriteAllLines(a[Array.IndexOf(a, "-dumpOut") + 1], o);
    }
}
