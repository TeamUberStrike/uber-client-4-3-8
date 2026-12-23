using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class IconRender
{
    [Serializable] class Item { public string name; public string prefab; public float[] cam; public bool glow; }
    [Serializable] class Spec { public int res = 96; public Item[] items; public float[] yaws; public float[] pitches; public bool persp; public float fov = 20f; }

    static string Arg(string n) { var a = Environment.GetCommandLineArgs(); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }

    public static void Run()
    {
        var spec = JsonUtility.FromJson<Spec>(File.ReadAllText(Arg("-iconSpec")));
        string outDir = Arg("-iconOut"); Directory.CreateDirectory(outDir);
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.42f, 0.44f, 0.48f);
        var camGo = new GameObject("IconCam"); var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor; cam.orthographic = !spec.persp; cam.fieldOfView = spec.fov;
        cam.nearClipPlane = 0.01f; cam.farClipPlane = 100f; cam.enabled = false;
        var key = new GameObject("Key").AddComponent<Light>(); key.type = LightType.Directional; key.intensity = 1.05f; key.color = new Color(1f, 0.96f, 0.9f);
        var fill = new GameObject("Fill").AddComponent<Light>(); fill.type = LightType.Directional; fill.intensity = 0.45f; fill.color = new Color(0.8f, 0.86f, 1f);
        key.transform.SetParent(camGo.transform); key.transform.localRotation = Quaternion.Euler(28f, -35f, 0f);
        fill.transform.SetParent(camGo.transform); fill.transform.localRotation = Quaternion.Euler(-10f, 50f, 0f);
        var rt = new RenderTexture(spec.res, spec.res, 24, RenderTextureFormat.ARGB32) { antiAliasing = spec.res >= 256 ? 8 : 1 };
        cam.targetTexture = rt;
        var tex = new Texture2D(spec.res, spec.res, TextureFormat.RGBA32, false);
        var log = new List<string>();
        foreach (var it in spec.items)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>(it.prefab);
            if (!pf) { log.Add("MISSING " + it.name); continue; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf);
            go.transform.position = Vector3.zero; go.transform.rotation = Quaternion.identity; go.transform.localScale = Vector3.one;
            var keep = new List<Renderer>();
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                bool fx = r is ParticleSystemRenderer || r.GetComponent<ParticleSystem>() || r is TrailRenderer || r is LineRenderer ||
                    System.Text.RegularExpressions.Regex.IsMatch(r.name, it.glow ? "(?i)flash|heatwave|bullet|projectile|trail|spark|smoke|shell|hand$|arm$|lightning" : "(?i)muzzle|flash|heatwave|bullet|projectile|trail|spark|smoke|shell|hand$|arm$|lightning");
                bool off = !r.gameObject.activeInHierarchy || !r.enabled;
                if (fx || off) r.enabled = false; else keep.Add(r);
            }
            if (keep.Count == 0) { log.Add("NOMESH " + it.name); UnityEngine.Object.DestroyImmediate(go); continue; }
            var b = keep[0].bounds; foreach (var r in keep) b.Encapsulate(r.bounds);
            float rad = b.extents.magnitude;
            var cams = new List<float[]>();
            if (it.cam != null && it.cam.Length >= 3) cams.Add(it.cam);
            else foreach (var y in spec.yaws) foreach (var p in spec.pitches) cams.Add(new[] { y, p, 0f });
            for (int ci = 0; ci < cams.Count; ci++)
            {
                var c = cams[ci];
                var rot = Quaternion.Euler(c[1], c[0], c[2]);
                float dist = spec.persp ? rad / Mathf.Tan(spec.fov * 0.5f * Mathf.Deg2Rad) * 1.05f : rad * 3f;
                camGo.transform.rotation = rot; camGo.transform.position = b.center - rot * Vector3.forward * dist;
                cam.orthographicSize = rad * 1.02f;
                var add = it.glow ? keep.Where(r => r.sharedMaterials.Any(m => m && m.shader && m.shader.name.Contains("Additive"))).ToList() : new List<Renderer>();
                var px = new Color32[3][];
                for (int pass = 0; pass < (add.Count > 0 ? 3 : 2); pass++)
                {
                    foreach (var r in add) r.enabled = pass == 2;
                    if (pass == 2) foreach (var r in keep) if (!add.Contains(r)) r.enabled = true;
                    cam.backgroundColor = pass == 1 ? new Color(1, 1, 1, 0) : new Color(0, 0, 0, 0);
                    cam.Render(); RenderTexture.active = rt;
                    tex.ReadPixels(new Rect(0, 0, spec.res, spec.res), 0, 0); tex.Apply(); px[pass] = tex.GetPixels32();
                }
                var o = new Color32[px[0].Length];
                for (int i = 0; i < o.Length; i++)
                {
                    var k = px[0][i]; var w = px[1][i];
                    int d = Math.Max(w.r - k.r, Math.Max(w.g - k.g, w.b - k.b));
                    float a = Mathf.Clamp01(1f - d / 255f);
                    if (px[2] != null)
                    {
                        var g = px[2][i];
                        float gr = Mathf.Max(0, g.r - k.r) / 255f, gg = Mathf.Max(0, g.g - k.g) / 255f, gb = Mathf.Max(0, g.b - k.b) / 255f;
                        float pr = k.r / 255f + gr, pg = k.g / 255f + gg, pb = k.b / 255f + gb;
                        float a2 = Mathf.Clamp01(Mathf.Max(a, Mathf.Max(pr, Mathf.Max(pg, pb))));
                        o[i] = a2 < 0.004f ? new Color32(0, 0, 0, 0) : new Color32((byte)Mathf.Min(255, pr / a2 * 255), (byte)Mathf.Min(255, pg / a2 * 255), (byte)Mathf.Min(255, pb / a2 * 255), (byte)(a2 * 255));
                        continue;
                    }
                    o[i] = a < 0.004f ? new Color32(0, 0, 0, 0) : new Color32((byte)Mathf.Min(255, k.r / a), (byte)Mathf.Min(255, k.g / a), (byte)Mathf.Min(255, k.b / a), (byte)(a * 255));
                }
                tex.SetPixels32(o); tex.Apply();
                string fn = it.cam != null && it.cam.Length >= 3 ? it.name + ".png" : it.name + "__" + ci.ToString("000") + ".png";
                File.WriteAllBytes(Path.Combine(outDir, fn), tex.EncodeToPNG());
            }
            log.Add("OK " + it.name + " " + cams.Count);
            UnityEngine.Object.DestroyImmediate(go);
        }
        RenderTexture.active = null;
        File.WriteAllLines(Path.Combine(outDir, "render_log.txt"), log);
        Debug.Log("ICONRENDER_DONE " + log.Count);
    }
}
