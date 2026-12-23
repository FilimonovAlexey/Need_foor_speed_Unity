using System.Text;
using UnityEditor;
using UnityEngine;

namespace Game.Editor
{
    public static class AssetInspector
    {
        public static void Inspect()
        {
            var sb = new StringBuilder();
            sb.AppendLine("INSPECT_BEGIN");
            foreach (var path in new[]
            {
                "Assets/_Project/Art/Cars/KenneyCarKit/sedan-sports.fbx",
                "Assets/_Project/Art/Cars/KenneyCarKit/race.fbx",
                "Assets/_Project/Art/City/KenneyCityRoads/road-straight.fbx",
                "Assets/_Project/Art/City/KenneyCityCommercial/building-a.fbx",
                "Assets/_Project/Art/Props/StreetLamp01/street_lamp_01.fbx"
            })
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (asset == null) { sb.AppendLine("MISSING " + path); continue; }
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(asset);
                sb.AppendLine("== " + path);
                Dump(inst.transform, 0, sb);
                var bounds = new Bounds();
                var first = true;
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                {
                    if (first) { bounds = r.bounds; first = false; } else { bounds.Encapsulate(r.bounds); }
                    var m = r.sharedMaterial;
                    sb.AppendLine("   renderer " + r.name + " mat=" + (m ? m.name : "null") + " shader=" + (m && m.shader ? m.shader.name : "null") + " bounds=" + r.bounds.size.ToString("F2"));
                }
                sb.AppendLine("   worldBounds center=" + bounds.center.ToString("F2") + " size=" + bounds.size.ToString("F2"));
                Object.DestroyImmediate(inst);
            }
            sb.AppendLine("INSPECT_END");
            Debug.Log(sb.ToString());
        }

        private static void Dump(Transform t, int depth, StringBuilder sb)
        {
            sb.AppendLine(new string(' ', depth * 2) + t.name + " pos=" + t.localPosition.ToString("F3") + " scale=" + t.localScale.ToString("F2"));
            foreach (Transform c in t) Dump(c, depth + 1, sb);
        }
    }
}
