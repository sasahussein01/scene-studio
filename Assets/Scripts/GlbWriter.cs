using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

// Writes a glTF 2.0 binary (GLB) with the skeleton, the skin and the authored keys.
// glTFast's exporter does not write skins or animation, so this is written by hand:
// node tree from the bones, one skin per skinned mesh with inverse bind matrices,
// and one animation whose channels are the user's own keyframes.
public static class GlbWriter
{
    class Bin
    {
        public readonly List<byte> bytes = new List<byte>();
        public readonly List<string> views = new List<string>();

        public int AddView(byte[] data, int target)
        {
            while (bytes.Count % 4 != 0) bytes.Add(0);
            int offset = bytes.Count;
            bytes.AddRange(data);
            views.Add("{\"buffer\":0,\"byteOffset\":" + offset + ",\"byteLength\":" + data.Length + (target > 0 ? ",\"target\":" + target : "") + "}");
            return views.Count - 1;
        }
    }

    static byte[] Floats(List<float> v)
    {
        var b = new byte[v.Count * 4];
        for (int i = 0; i < v.Count; i++) Buffer.BlockCopy(BitConverter.GetBytes(v[i]), 0, b, i * 4, 4);
        return b;
    }

    static byte[] UInts(List<int> v)
    {
        var b = new byte[v.Count * 4];
        for (int i = 0; i < v.Count; i++) Buffer.BlockCopy(BitConverter.GetBytes((uint)v[i]), 0, b, i * 4, 4);
        return b;
    }

    static byte[] UShorts(List<int> v)
    {
        var b = new byte[v.Count * 2];
        for (int i = 0; i < v.Count; i++) Buffer.BlockCopy(BitConverter.GetBytes((ushort)v[i]), 0, b, i * 2, 2);
        return b;
    }

    // m[0..15] is already column major, which is what glTF wants
    static byte[] Mat4(Matrix4x4 m)
    {
        var b = new byte[64];
        for (int i = 0; i < 16; i++) Buffer.BlockCopy(BitConverter.GetBytes(m[i]), 0, b, i * 4, 4);
        return b;
    }

    public static string ExportAnimated(GameObject root, RigView rig, string path)
    {
        if (root == null) return "Nothing to export";
        var smrs = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
        if (smrs.Length == 0) return "This model has no skinned mesh, so there is no skeleton to write";

        // every bone, in a stable order
        var bones = new List<Transform>();
        foreach (var sm in smrs)
            foreach (var b in sm.bones)
                if (b != null && !bones.Contains(b)) bones.Add(b);
        if (bones.Count == 0) return "This model has no bones to write";

        var bin = new Bin();
        var accessors = new List<string>();
        var meshes = new List<string>();
        var materials = new List<string>();
        var nodes = new List<string>();

        int Accessor(int view, int count, string type, int comp, string minMax)
        {
            accessors.Add("{\"bufferView\":" + view + ",\"componentType\":" + comp + ",\"count\":" + count + ",\"type\":\"" + type + "\"" + (minMax.Length > 0 ? "," + minMax : "") + "}");
            return accessors.Count - 1;
        }

        // node 0 is the scene root, then one node per bone, then one node per mesh
        var boneNode = new Dictionary<Transform, int>();
        for (int i = 0; i < bones.Count; i++) boneNode[bones[i]] = 1 + i;

        var meshNodeIndex = new List<int>();
        int meshNodeStart = 1 + bones.Count;

        // meshes, one per skinned renderer, one primitive per submesh
        var skinJointLists = new List<List<int>>();
        var skinIbms = new List<int>();
        var meshSkin = new List<int>();

        for (int s = 0; s < smrs.Length; s++)
        {
            var sm = smrs[s];
            var mesh = sm.sharedMesh;
            if (mesh == null) continue;

            // skin: joints in the renderer's own bone order, which is what the weights index
            var joints = new List<int>();
            foreach (var b in sm.bones) joints.Add(boneNode.ContainsKey(b) ? boneNode[b] : 0);
            skinJointLists.Add(joints);

            var ibm = new List<float>();
            var bp = mesh.bindposes;
            for (int i = 0; i < bp.Length; i++) for (int k = 0; k < 16; k++) ibm.Add(bp[i][k]);
            int ibmView = bin.AddView(Floats(ibm), 0);
            skinIbms.Add(Accessor(ibmView, bp.Length, "MAT4", 5126, ""));

            var verts = mesh.vertices;
            var norms = mesh.normals;
            var uvs = mesh.uv;
            var bw = mesh.boneWeights;
            var pos = new List<float>(); var nrm = new List<float>(); var uv = new List<float>();
            var j0 = new List<int>(); var w0 = new List<float>();
            for (int i = 0; i < verts.Length; i++)
            {
                pos.Add(verts[i].x); pos.Add(verts[i].y); pos.Add(verts[i].z);
                var nn = i < norms.Length ? norms[i] : Vector3.up;
                nrm.Add(nn.x); nrm.Add(nn.y); nrm.Add(nn.z);
                var u = i < uvs.Length ? uvs[i] : Vector2.zero;
                uv.Add(u.x); uv.Add(u.y);
                var w = i < bw.Length ? bw[i] : new BoneWeight();
                j0.Add(w.boneIndex0); j0.Add(w.boneIndex1); j0.Add(w.boneIndex2); j0.Add(w.boneIndex3);
                w0.Add(w.weight0); w0.Add(w.weight1); w0.Add(w.weight2); w0.Add(w.weight3);
            }
            int posAcc = Accessor(bin.AddView(Floats(pos), 34962), verts.Length, "VEC3", 5126, "\"min\":[" + Min3(verts) + "],\"max\":[" + Max3(verts) + "]");
            int nrmAcc = Accessor(bin.AddView(Floats(nrm), 34962), verts.Length, "VEC3", 5126, "");
            int uvAcc = Accessor(bin.AddView(Floats(uv), 34962), verts.Length, "VEC2", 5126, "");
            int jAcc = Accessor(bin.AddView(UShorts(j0), 34962), verts.Length, "VEC4", 5123, "");
            int wAcc = Accessor(bin.AddView(Floats(w0), 34962), verts.Length, "VEC4", 5126, "");

            var prims = new List<string>();
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var tris = mesh.GetTriangles(sub);
                int idxAcc = Accessor(bin.AddView(UInts(new List<int>(tris)), 34963), tris.Length, "SCALAR", 5125, "");
                int matIndex = 0;
                var mats = sm.sharedMaterials;
                if (sub < mats.Length && mats[sub] != null)
                {
                    var c = mats[sub].color;
                    materials.Add("{\"name\":\"" + Esc(mats[sub].name) + "\",\"pbrMetallicRoughness\":{\"baseColorFactor\":[" + c.r.ToString("0.####") + "," + c.g.ToString("0.####") + "," + c.b.ToString("0.####") + "," + c.a.ToString("0.####") + "],\"metallicFactor\":0.1,\"roughnessFactor\":0.7}}");
                    matIndex = materials.Count - 1;
                }
                prims.Add("{\"attributes\":{\"POSITION\":" + posAcc + ",\"NORMAL\":" + nrmAcc + ",\"TEXCOORD_0\":" + uvAcc + ",\"JOINTS_0\":" + jAcc + ",\"WEIGHTS_0\":" + wAcc + "},\"indices\":" + idxAcc + ",\"material\":" + matIndex + ",\"mode\":4}");
            }
            meshes.Add("{\"name\":\"" + Esc(sm.name) + "\",\"primitives\":[" + string.Join(",", prims.ToArray()) + "]}");
            meshSkin.Add(meshes.Count - 1);
        }

        // ---- animation: the authored keys, one channel per bone per path
        var channels = new List<string>();
        var samplers = new List<string>();
        int animatedBones = 0;
        float lastTime = 0f;
        if (rig != null && rig.keys != null && rig.keys.Count > 0)
        {
            foreach (var kv in rig.keys)
            {
                if (kv.Key < 0 || kv.Key >= rig.bones.Length || rig.bones[kv.Key] == null) continue;
                var tr = rig.bones[kv.Key];
                int nodeIdx;
                if (!boneNode.TryGetValue(tr, out nodeIdx)) continue;
                var k = kv.Value;
                if (k == null || k.t.Count == 0) continue;
                animatedBones++;

                var times = new List<float>(k.t);
                int tView = bin.AddView(Floats(times), 0);
                int tAcc = Accessor(tView, times.Count, "SCALAR", 5126, "\"min\":[" + times[0].ToString("0.#####") + "],\"max\":[" + times[times.Count - 1].ToString("0.#####") + "]");
                if (times[times.Count - 1] > lastTime) lastTime = times[times.Count - 1];

                var rot = new List<float>();
                for (int i = 0; i < k.r.Count; i++) { var q = k.r[i]; rot.Add(q.x); rot.Add(q.y); rot.Add(q.z); rot.Add(q.w); }
                int rAcc = Accessor(bin.AddView(Floats(rot), 0), k.r.Count, "VEC4", 5126, "");
                samplers.Add("{\"input\":" + tAcc + ",\"output\":" + rAcc + ",\"interpolation\":\"LINEAR\"}");
                channels.Add("{\"sampler\":" + (samplers.Count - 1) + ",\"target\":{\"node\":" + nodeIdx + ",\"path\":\"rotation\"}}");

                bool moves = false;
                for (int i = 1; i < k.p.Count; i++) if ((k.p[i] - k.p[0]).sqrMagnitude > 1e-10f) { moves = true; break; }
                if (moves)
                {
                    var pos2 = new List<float>();
                    for (int i = 0; i < k.p.Count; i++) { pos2.Add(k.p[i].x); pos2.Add(k.p[i].y); pos2.Add(k.p[i].z); }
                    int pAcc = Accessor(bin.AddView(Floats(pos2), 0), k.p.Count, "VEC3", 5126, "");
                    samplers.Add("{\"input\":" + tAcc + ",\"output\":" + pAcc + ",\"interpolation\":\"LINEAR\"}");
                    channels.Add("{\"sampler\":" + (samplers.Count - 1) + ",\"target\":{\"node\":" + nodeIdx + ",\"path\":\"translation\"}}");
                }
            }
        }

        // ---- nodes: node 0 is the scene root, then one per bone, then one per mesh
        var rootChildren = new List<int>();
        var childrenOf = new Dictionary<int, List<int>>();
        for (int i = 0; i < bones.Count; i++)
        {
            var tr = bones[i];
            int parentNode = -1;
            var p = tr.parent;
            while (p != null) { if (boneNode.ContainsKey(p)) { parentNode = boneNode[p]; break; } p = p.parent; }
            if (parentNode >= 0)
            {
                if (!childrenOf.ContainsKey(parentNode)) childrenOf[parentNode] = new List<int>();
                childrenOf[parentNode].Add(boneNode[tr]);
            }
            else rootChildren.Add(boneNode[tr]);
        }
        for (int i = 0; i < bones.Count; i++)
        {
            var tr = bones[i];
            var lp = tr.localPosition; var lr = tr.localRotation; var ls = tr.localScale;
            var sb = new StringBuilder();
            sb.Append("{\"name\":\"").Append(Esc(tr.name)).Append("\",\"translation\":[").Append(F(lp.x)).Append(",").Append(F(lp.y)).Append(",").Append(F(lp.z)).Append("]");
            sb.Append(",\"rotation\":[").Append(F(lr.x)).Append(",").Append(F(lr.y)).Append(",").Append(F(lr.z)).Append(",").Append(F(lr.w)).Append("]");
            sb.Append(",\"scale\":[").Append(F(ls.x)).Append(",").Append(F(ls.y)).Append(",").Append(F(ls.z)).Append("]");
            List<int> ch;
            if (childrenOf.TryGetValue(1 + i, out ch)) sb.Append(",\"children\":[").Append(string.Join(",", Array.ConvertAll(ch.ToArray(), x => x.ToString()))).Append("]");
            sb.Append("}");
            nodes.Add(sb.ToString());
        }

        var skins = new List<string>();
        for (int s = 0; s < skinJointLists.Count; s++)
        {
            skins.Add("{\"name\":\"skin" + s + "\",\"joints\":[" + string.Join(",", Array.ConvertAll(skinJointLists[s].ToArray(), x => x.ToString())) + "],\"inverseBindMatrices\":" + skinIbms[s] + "}");
            int nodeIdx = meshNodeStart + s;
            nodes.Add("{\"name\":\"mesh" + s + "\",\"mesh\":" + meshSkin[s] + ",\"skin\":" + s + "}");
            meshNodeIndex.Add(nodeIdx);
            rootChildren.Add(nodeIdx);
        }

        var gltf = new StringBuilder();
        gltf.Append("{\"asset\":{\"version\":\"2.0\",\"generator\":\"Scene Studio\"},");
        gltf.Append("\"scene\":0,\"scenes\":[{\"nodes\":[0]}],");
        gltf.Append("\"nodes\":[{\"name\":\"SceneStudioRoot\",\"children\":[" + string.Join(",", Array.ConvertAll(rootChildren.ToArray(), x => x.ToString())) + "]}");
        foreach (var n in nodes) gltf.Append("," + n);
        gltf.Append("],\"meshes\":[" + string.Join(",", meshes.ToArray()) + "]");
        if (materials.Count > 0) gltf.Append(",\"materials\":[" + string.Join(",", materials.ToArray()) + "]");
        gltf.Append(",\"skins\":[" + string.Join(",", skins.ToArray()) + "]");
        if (channels.Count > 0)
            gltf.Append(",\"animations\":[{\"name\":\"My clip\",\"channels\":[" + string.Join(",", channels.ToArray()) + "],\"samplers\":[" + string.Join(",", samplers.ToArray()) + "]}]");
        gltf.Append(",\"accessors\":[" + string.Join(",", accessors.ToArray()) + "]");
        gltf.Append(",\"bufferViews\":[" + string.Join(",", bin.views.ToArray()) + "]");
        gltf.Append(",\"buffers\":[{\"byteLength\":" + bin.bytes.Count + "}]");
        gltf.Append("}");

        // ---- GLB container
        var json = Encoding.UTF8.GetBytes(gltf.ToString());
        int jsonPad = (4 - json.Length % 4) % 4;
        int binPad = (4 - bin.bytes.Count % 4) % 4;
        int total = 12 + 8 + json.Length + jsonPad + 8 + bin.bytes.Count + binPad;
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (var w = new BinaryWriter(fs))
        {
            w.Write(0x46546C67u); w.Write(2u); w.Write((uint)total);
            w.Write((uint)(json.Length + jsonPad)); w.Write(0x4E4F534Au);
            w.Write(json); for (int i = 0; i < jsonPad; i++) w.Write((byte)0x20);
            w.Write((uint)(bin.bytes.Count + binPad)); w.Write(0x004E4942u);
            w.Write(bin.bytes.ToArray()); for (int i = 0; i < binPad; i++) w.Write((byte)0);
        }
        return "Exported animated GLB\n" + path + "\nbones " + bones.Count + ", skins " + skins.Count + ", channels " + channels.Count + ", animated bones " + animatedBones + ", last key " + lastTime.ToString("0.00") + " s, " + total + " bytes";
    }

    // The whole scene as one GLB, with object animation baked at the project frame rate. Baking
    // rather than writing the raw keys keeps the easing exactly as it plays in the app, and it is
    // what any DCC expects to read back.
    public static string ExportScene(List<Node> nodes, float dur, int fps, string path)
    {
        if (nodes == null || nodes.Count == 0) return "Nothing to export";
        var bin = new Bin();
        var accessors = new List<string>();
        var meshes = new List<string>();
        var materials = new List<string>();
        var nodesJson = new List<string>();
        var channels = new List<string>();
        var samplers = new List<string>();

        int Accessor(int view, int count, string type, int comp, string minMax)
        {
            accessors.Add("{\"bufferView\":" + view + ",\"componentType\":" + comp + ",\"count\":" + count + ",\"type\":\"" + type + "\"" + (minMax.Length > 0 ? "," + minMax : "") + "}");
            return accessors.Count - 1;
        }

        var exported = new List<Node>();
        var images = new List<string>();
        var textures = new List<string>();
        var texIndexByPath = new Dictionary<string, int>();
        int tooBig = 0, missing = 0;
        const long TexCap = 8L * 1024 * 1024;
        int animated = 0;
        float lastTime = 0f;
        int fpsUse = Mathf.Clamp(fps <= 0 ? 30 : fps, 1, 120);

        for (int i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            if (n == null || n.hidden) continue;
            var mf = n.GetComponent<MeshFilter>();
            var mr = n.GetComponent<MeshRenderer>();
            if (mf == null || mf.sharedMesh == null || mr == null) continue;
            var mesh = mf.sharedMesh;

            var verts = mesh.vertices;
            var norms = mesh.normals;
            var uvs = mesh.uv;
            var pos = new List<float>(); var nrm = new List<float>(); var uv = new List<float>();
            for (int v = 0; v < verts.Length; v++)
            {
                pos.Add(verts[v].x); pos.Add(verts[v].y); pos.Add(verts[v].z);
                var nn = v < norms.Length ? norms[v] : Vector3.up;
                nrm.Add(nn.x); nrm.Add(nn.y); nrm.Add(nn.z);
                var u = v < uvs.Length ? uvs[v] : Vector2.zero;
                uv.Add(u.x); uv.Add(u.y);
            }
            int posAcc = Accessor(bin.AddView(Floats(pos), 34962), verts.Length, "VEC3", 5126, "\"min\":[" + Min3(verts) + "],\"max\":[" + Max3(verts) + "]");
            int nrmAcc = Accessor(bin.AddView(Floats(nrm), 34962), verts.Length, "VEC3", 5126, "");
            int uvAcc = Accessor(bin.AddView(Floats(uv), 34962), verts.Length, "VEC2", 5126, "");

            var tris = mesh.triangles;
            int idxAcc;
            if (verts.Length <= 65535)
            {
                var us = new List<int>(tris);
                idxAcc = Accessor(bin.AddView(UShorts(us), 34963), tris.Length, "SCALAR", 5123, "");
            }
            else
            {
                var ui = new List<int>(tris);
                idxAcc = Accessor(bin.AddView(UInts(ui), 34963), tris.Length, "SCALAR", 5125, "");
            }

            var col = n.color;
            string texRef = "";
            if (!string.IsNullOrEmpty(n.tex))
            {
                int ti;
                if (!texIndexByPath.TryGetValue(n.tex, out ti))
                {
                    ti = -1;
                    if (!File.Exists(n.tex)) missing++;
                    else
                    {
                        var tb = File.ReadAllBytes(n.tex);
                        if (tb.LongLength > TexCap) tooBig++;
                        else
                        {
                            images.Add("{\"bufferView\":" + bin.AddView(tb, 0) + ",\"mimeType\":\"image/png\"}");
                            textures.Add("{\"sampler\":0,\"source\":" + (images.Count - 1) + "}");
                            ti = textures.Count - 1;
                        }
                    }
                    texIndexByPath[n.tex] = ti;
                }
                if (ti >= 0) texRef = ",\"baseColorTexture\":{\"index\":" + ti + ",\"texCoord\":0}";
            }
            materials.Add("{\"name\":\"mat" + i + "\",\"pbrMetallicRoughness\":{\"baseColorFactor\":[" + F(col.r) + "," + F(col.g) + "," + F(col.b) + "," + F(col.a) + "],\"metallicFactor\":" + F(n.metallic) + ",\"roughnessFactor\":" + F(1f - n.gloss) + texRef + "}}");
            meshes.Add("{\"name\":\"mesh" + i + "\",\"primitives\":[{\"attributes\":{\"POSITION\":" + posAcc + ",\"NORMAL\":" + nrmAcc + ",\"TEXCOORD_0\":" + uvAcc + "},\"indices\":" + idxAcc + ",\"material\":" + (materials.Count - 1) + "}]}");

            int nodeIdx = nodesJson.Count + 1;   // node 0 is the scene root
            var p0 = n.transform.position; var q0 = n.transform.rotation; var s0 = n.transform.localScale;
            nodesJson.Add("{\"name\":\"" + Esc(n.kind + "_" + i) + "\",\"mesh\":" + (meshes.Count - 1) +
                ",\"translation\":[" + F(p0.x) + "," + F(p0.y) + "," + F(p0.z) + "]" +
                ",\"rotation\":[" + F(q0.x) + "," + F(q0.y) + "," + F(q0.z) + "," + F(q0.w) + "]" +
                ",\"scale\":[" + F(s0.x) + "," + F(s0.y) + "," + F(s0.z) + "]}");
            exported.Add(n);

            if (n.keys == null || n.keys.Count == 0) continue;

            // bake the object's move at the frame rate
            int frames = Mathf.Max(1, Mathf.CeilToInt(dur * fpsUse));
            var times = new List<float>();
            var tr = new List<float>(); var ro = new List<float>(); var sc = new List<float>();
            for (int f = 0; f <= frames; f++)
            {
                float t = Mathf.Min(dur, f / (float)fpsUse);
                times.Add(t);
                Vector3 p; Quaternion r; Vector3 s3;
                ObjAnim.Sample(n, t, out p, out r, out s3);
                tr.Add(p.x); tr.Add(p.y); tr.Add(p.z);
                ro.Add(r.x); ro.Add(r.y); ro.Add(r.z); ro.Add(r.w);
                sc.Add(s3.x); sc.Add(s3.y); sc.Add(s3.z);
            }
            if (times.Count > 0 && times[times.Count - 1] > lastTime) lastTime = times[times.Count - 1];
            int tAcc = Accessor(bin.AddView(Floats(times), 0), times.Count, "SCALAR", 5126,
                "\"min\":[" + F(times[0]) + "],\"max\":[" + F(times[times.Count - 1]) + "]");
            int trAcc = Accessor(bin.AddView(Floats(tr), 0), times.Count, "VEC3", 5126, "");
            int roAcc = Accessor(bin.AddView(Floats(ro), 0), times.Count, "VEC4", 5126, "");
            int scAcc = Accessor(bin.AddView(Floats(sc), 0), times.Count, "VEC3", 5126, "");
            samplers.Add("{\"input\":" + tAcc + ",\"output\":" + trAcc + ",\"interpolation\":\"LINEAR\"}");
            channels.Add("{\"sampler\":" + (samplers.Count - 1) + ",\"target\":{\"node\":" + nodeIdx + ",\"path\":\"translation\"}}");
            samplers.Add("{\"input\":" + tAcc + ",\"output\":" + roAcc + ",\"interpolation\":\"LINEAR\"}");
            channels.Add("{\"sampler\":" + (samplers.Count - 1) + ",\"target\":{\"node\":" + nodeIdx + ",\"path\":\"rotation\"}}");
            samplers.Add("{\"input\":" + tAcc + ",\"output\":" + scAcc + ",\"interpolation\":\"LINEAR\"}");
            channels.Add("{\"sampler\":" + (samplers.Count - 1) + ",\"target\":{\"node\":" + nodeIdx + ",\"path\":\"scale\"}}");
            animated++;
        }

        if (meshes.Count == 0) return "Nothing visible to export";

        var kids = new List<string>();
        for (int i = 0; i < nodesJson.Count; i++) kids.Add((i + 1).ToString());
        var gltf = new StringBuilder();
        gltf.Append("{\"asset\":{\"version\":\"2.0\",\"generator\":\"Scene Studio\"},");
        gltf.Append("\"scene\":0,\"scenes\":[{\"nodes\":[0]}],");
        gltf.Append("\"nodes\":[{\"name\":\"SceneStudioRoot\",\"children\":[" + string.Join(",", kids.ToArray()) + "]}");
        foreach (var nj in nodesJson) gltf.Append("," + nj);
        gltf.Append("],\"meshes\":[" + string.Join(",", meshes.ToArray()) + "]");
        gltf.Append(",\"materials\":[" + string.Join(",", materials.ToArray()) + "]");
        if (textures.Count > 0)
        {
            gltf.Append(",\"textures\":[" + string.Join(",", textures.ToArray()) + "]");
            gltf.Append(",\"images\":[" + string.Join(",", images.ToArray()) + "]");
            gltf.Append(",\"samplers\":[{\"magFilter\":9729,\"minFilter\":9987,\"wrapS\":10497,\"wrapT\":10497}]");
        }
        if (channels.Count > 0)
            gltf.Append(",\"animations\":[{\"name\":\"My clip\",\"channels\":[" + string.Join(",", channels.ToArray()) + "],\"samplers\":[" + string.Join(",", samplers.ToArray()) + "]}]");
        gltf.Append(",\"accessors\":[" + string.Join(",", accessors.ToArray()) + "]");
        gltf.Append(",\"bufferViews\":[" + string.Join(",", bin.views.ToArray()) + "]");
        gltf.Append(",\"buffers\":[{\"byteLength\":" + bin.bytes.Count + "}]}");
        Write(path, gltf, bin);
        string texNote = textures.Count == 0 ? ", no textures" : (", textures " + textures.Count + (tooBig > 0 ? " (" + tooBig + " over the 8 MB limit, left as flat colour)" : "") + (missing > 0 ? " (" + missing + " file missing)" : ""));
        return "Exported scene GLB\n" + path + "\nobjects " + exported.Count + ", animated " + animated + ", channels " + channels.Count + ", last key " + lastTime.ToString("0.00") + " s" + texNote + ", " + (bin.bytes.Count + gltf.Length) + " bytes";
    }

    static void Write(string path, StringBuilder gltf, Bin bin)
    {
        var json = Encoding.UTF8.GetBytes(gltf.ToString());
        int jsonPad = (4 - json.Length % 4) % 4;
        int binPad = (4 - bin.bytes.Count % 4) % 4;
        int total = 12 + 8 + json.Length + jsonPad + 8 + bin.bytes.Count + binPad;
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (var w = new BinaryWriter(fs))
        {
            w.Write(0x46546C67u); w.Write(2u); w.Write((uint)total);
            w.Write((uint)(json.Length + jsonPad)); w.Write(0x4E4F534Au);
            w.Write(json); for (int i = 0; i < jsonPad; i++) w.Write((byte)0x20);
            w.Write((uint)(bin.bytes.Count + binPad)); w.Write(0x004E4942u);
            w.Write(bin.bytes.ToArray()); for (int i = 0; i < binPad; i++) w.Write((byte)0);
        }
    }

    static string F(float v) { return v.ToString("0.#####"); }
    static string Esc(string s) { return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\""); }
    static string Min3(Vector3[] v)
    {
        var m = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        foreach (var x in v) { m.x = Mathf.Min(m.x, x.x); m.y = Mathf.Min(m.y, x.y); m.z = Mathf.Min(m.z, x.z); }
        return F(m.x) + "," + F(m.y) + "," + F(m.z);
    }
    static string Max3(Vector3[] v)
    {
        var m = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        foreach (var x in v) { m.x = Mathf.Max(m.x, x.x); m.y = Mathf.Max(m.y, x.y); m.z = Mathf.Max(m.z, x.z); }
        return F(m.x) + "," + F(m.y) + "," + F(m.z);
    }
}
