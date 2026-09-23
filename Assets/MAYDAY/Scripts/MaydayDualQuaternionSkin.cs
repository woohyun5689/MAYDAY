using System;
using UnityEngine;

namespace Mayday
{
    /// <summary>
    /// Preserves the Blender source's dual quaternion skinning at runtime.
    /// Positions use normalized, hemisphere-aligned dual quaternion blending.
    /// The imported mesh and its weights are never modified.
    /// No automatic edit-mode execution: UpdateSkinNow is an explicit validation hook.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SkinnedMeshRenderer))]
    [DefaultExecutionOrder(10000)]
    public sealed class MaydayDualQuaternionSkin : MonoBehaviour
    {
        [SerializeField] private SkinnedMeshRenderer sourceRenderer;

        private Mesh runtimeMesh;
        private GameObject outputObject;
        private MeshFilter outputFilter;
        private MeshRenderer outputRenderer;
        private bool previousSourceEnabled;
        private bool initialized;
        private bool warned;

        private Transform[] bones;
        private Matrix4x4[] bindposes;
        private Matrix4x4[] skinMatrices;
        private Vector4[] realQuaternions;
        private Vector4[] dualQuaternions;
        private BoneWeight[] weights;
        private int[] singleBoneIndices;
        private Vector3[] restVertices;
        private Vector3[] restNormals;
        private Vector4[] restTangents;
        private Vector3[] vertices;
        private Vector3[] normals;
        private Vector4[] tangents;
        private bool hasNormals;
        private bool hasTangents;

        public SkinnedMeshRenderer SourceRenderer => sourceRenderer;
        public Mesh RuntimeMesh => runtimeMesh;
        public bool IsInitialized => initialized;
        public bool LastSampleUsedDualQuaternion { get; private set; }

        public void Configure(SkinnedMeshRenderer source)
        {
            if (source != sourceRenderer)
            {
                ClearPreview();
                sourceRenderer = source;
                warned = false;
            }
            if (Application.isPlaying && isActiveAndEnabled)
                UpdateSkinNow();
        }

        private void OnEnable()
        {
            if (Application.isPlaying)
                UpdateSkinNow();
        }

        private void LateUpdate()
        {
            if (Application.isPlaying)
                UpdateSkinNow();
        }

        private void OnDisable() => ClearPreview();
        private void OnDestroy() => ClearPreview();

        private void WarnOnce(string message)
        {
            if (warned) return;
            warned = true;
            Debug.LogWarning("MAYDAY dual quaternion skin: " + message, this);
        }

        private bool Initialize()
        {
            if (initialized) return true;
            if (sourceRenderer == null) sourceRenderer = GetComponent<SkinnedMeshRenderer>();
            if (sourceRenderer == null || sourceRenderer.gameObject != gameObject)
            {
                WarnOnce("Assign the SkinnedMeshRenderer on this GameObject.");
                return false;
            }

            Mesh sourceMesh = sourceRenderer.sharedMesh;
            if (sourceMesh == null || !sourceMesh.isReadable)
            {
                WarnOnce("The imported character mesh must have Read/Write enabled. Original renderer retained.");
                return false;
            }
            if (sourceMesh.blendShapeCount != 0)
            {
                WarnOnce("This character component does not evaluate blend shapes. Original renderer retained.");
                return false;
            }

            bones = sourceRenderer.bones;
            bindposes = sourceMesh.bindposes;
            weights = sourceMesh.boneWeights;
            restVertices = sourceMesh.vertices;
            restNormals = sourceMesh.normals;
            restTangents = sourceMesh.tangents;
            if (bindposes.Length == 0 || bindposes.Length > bones.Length || weights.Length != restVertices.Length)
            {
                WarnOnce("Bone, bind-pose, and vertex-weight arrays do not match. Original renderer retained.");
                return false;
            }

            // MAYDAY meshes have at most three influences. Refuse more than four
            // instead of silently truncating another asset's modern BoneWeight1 data.
            // Unity owns this NativeArray view; it must not be disposed here.
            var counts = sourceMesh.GetBonesPerVertex();
            for (int i = 0; i < counts.Length; ++i)
            {
                if (counts[i] <= 4) continue;
                WarnOnce("This component supports up to four influences per vertex. Original renderer retained.");
                return false;
            }

            singleBoneIndices = new int[weights.Length];
            for (int i = 0; i < weights.Length; ++i)
            {
                BoneWeight w = weights[i];
                int count = 0;
                int first = -1;
                if (!ValidateInfluence(w.boneIndex0, w.weight0, ref count, ref first) ||
                    !ValidateInfluence(w.boneIndex1, w.weight1, ref count, ref first) ||
                    !ValidateInfluence(w.boneIndex2, w.weight2, ref count, ref first) ||
                    !ValidateInfluence(w.boneIndex3, w.weight3, ref count, ref first))
                {
                    WarnOnce("A positive vertex weight references a missing bone. Original renderer retained.");
                    return false;
                }
                singleBoneIndices[i] = count == 1 ? first : -1;
            }

            hasNormals = restNormals.Length == restVertices.Length;
            hasTangents = restTangents.Length == restVertices.Length;
            vertices = new Vector3[restVertices.Length];
            normals = hasNormals ? new Vector3[restVertices.Length] : null;
            tangents = hasTangents ? new Vector4[restVertices.Length] : null;
            skinMatrices = new Matrix4x4[bindposes.Length];
            realQuaternions = new Vector4[bindposes.Length];
            dualQuaternions = new Vector4[bindposes.Length];

            runtimeMesh = Instantiate(sourceMesh);
            runtimeMesh.name = sourceMesh.name + " (MAYDAY runtime DQ)";
            runtimeMesh.hideFlags = HideFlags.DontSave;
            runtimeMesh.MarkDynamic();

            // A dedicated identity child avoids multiple Renderer components on
            // the original object and leaves all imported components untouched.
            outputObject = new GameObject("DQ_RenderedMesh");
            outputObject.hideFlags = HideFlags.DontSave;
            outputObject.layer = gameObject.layer;
            outputObject.transform.SetParent(transform, false);
            outputObject.transform.localPosition = Vector3.zero;
            outputObject.transform.localRotation = Quaternion.identity;
            outputObject.transform.localScale = Vector3.one;
            outputFilter = outputObject.AddComponent<MeshFilter>();
            outputRenderer = outputObject.AddComponent<MeshRenderer>();
            previousSourceEnabled = sourceRenderer.enabled;

            outputFilter.sharedMesh = runtimeMesh;
            outputRenderer.sharedMaterials = sourceRenderer.sharedMaterials;
            outputRenderer.shadowCastingMode = sourceRenderer.shadowCastingMode;
            outputRenderer.receiveShadows = sourceRenderer.receiveShadows;
            outputRenderer.lightProbeUsage = sourceRenderer.lightProbeUsage;
            outputRenderer.reflectionProbeUsage = sourceRenderer.reflectionProbeUsage;
            outputRenderer.probeAnchor = sourceRenderer.probeAnchor;
            outputRenderer.renderingLayerMask = sourceRenderer.renderingLayerMask;
            outputRenderer.sortingLayerID = sourceRenderer.sortingLayerID;
            outputRenderer.sortingOrder = sourceRenderer.sortingOrder;
            outputRenderer.motionVectorGenerationMode = sourceRenderer.motionVectorGenerationMode;
            outputRenderer.enabled = previousSourceEnabled;
            sourceRenderer.enabled = false;
            initialized = true;
            return true;
        }

        private bool ValidateInfluence(int index, float weight, ref int count, ref int first)
        {
            if (weight <= 0.00000001f) return true;
            if (index < 0 || index >= bindposes.Length || bones[index] == null ||
                float.IsNaN(weight) || float.IsInfinity(weight)) return false;
            if (first < 0) first = index;
            ++count;
            return true;
        }

        /// <summary>
        /// Explicitly sample the current bone transforms, including during an editor
        /// validation run. Caller must ClearPreview afterwards. No assets are saved.
        /// </summary>
        public bool UpdateSkinNow()
        {
            if (!Initialize()) return false;
            Matrix4x4 worldToLocal = sourceRenderer.transform.worldToLocalMatrix;
            bool rigidMatrices = true;
            for (int i = 0; i < bindposes.Length; ++i)
            {
                if (bones[i] == null)
                {
                    WarnOnce("A runtime bone was removed. Original renderer restored.");
                    ClearPreview();
                    return false;
                }
                Matrix4x4 matrix = worldToLocal * bones[i].localToWorldMatrix * bindposes[i];
                skinMatrices[i] = matrix;
                rigidMatrices &= IsRigid(matrix);
                Quaternion rotation = matrix.rotation.normalized;
                Vector3 t = new Vector3(matrix.m03, matrix.m13, matrix.m23);
                Vector3 r = new Vector3(rotation.x, rotation.y, rotation.z);
                Vector3 dualVector = 0.5f * (rotation.w * t + Vector3.Cross(t, r));
                realQuaternions[i] = new Vector4(r.x, r.y, r.z, rotation.w);
                dualQuaternions[i] = new Vector4(dualVector.x, dualVector.y, dualVector.z, -0.5f * Vector3.Dot(t, r));
            }
            LastSampleUsedDualQuaternion = rigidMatrices;
            if (!rigidMatrices)
                WarnOnce("Non-rigid bone skin matrices detected; this sample uses linear skinning because DQ does not preserve nonuniform scale or shear.");

            Vector3 minimum = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
            Vector3 maximum = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < restVertices.Length; ++i)
            {
                int singleBone = singleBoneIndices[i];
                if (singleBone >= 0)
                {
                    Matrix4x4 matrix = skinMatrices[singleBone];
                    vertices[i] = matrix.MultiplyPoint3x4(restVertices[i]);
                    if (hasNormals) normals[i] = matrix.MultiplyVector(restNormals[i]).normalized;
                    if (hasTangents)
                    {
                        Vector3 tangent = matrix.MultiplyVector(new Vector3(restTangents[i].x, restTangents[i].y, restTangents[i].z)).normalized;
                        tangents[i] = new Vector4(tangent.x, tangent.y, tangent.z, restTangents[i].w);
                    }
                }
                else if (rigidMatrices)
                {
                    SkinDualQuaternion(i);
                }
                else
                {
                    SkinLinear(i);
                }
                minimum = Vector3.Min(minimum, vertices[i]);
                maximum = Vector3.Max(maximum, vertices[i]);
            }

            runtimeMesh.vertices = vertices;
            if (hasNormals) runtimeMesh.normals = normals;
            if (hasTangents) runtimeMesh.tangents = tangents;
            if (vertices.Length > 0)
            {
                Bounds bounds = new Bounds();
                bounds.SetMinMax(minimum, maximum);
                runtimeMesh.bounds = bounds;
            }
            return true;
        }

        private static bool IsRigid(Matrix4x4 m)
        {
            Vector3 x = new Vector3(m.m00, m.m10, m.m20);
            Vector3 y = new Vector3(m.m01, m.m11, m.m21);
            Vector3 z = new Vector3(m.m02, m.m12, m.m22);
            const float tolerance = 0.002f;
            return Mathf.Abs(x.sqrMagnitude - 1f) < tolerance &&
                   Mathf.Abs(y.sqrMagnitude - 1f) < tolerance &&
                   Mathf.Abs(z.sqrMagnitude - 1f) < tolerance &&
                   Mathf.Abs(Vector3.Dot(x, y)) < tolerance &&
                   Mathf.Abs(Vector3.Dot(x, z)) < tolerance &&
                   Mathf.Abs(Vector3.Dot(y, z)) < tolerance &&
                   Vector3.Dot(Vector3.Cross(x, y), z) > 0f;
        }

        private void SkinDualQuaternion(int vertex)
        {
            BoneWeight w = weights[vertex];
            int first = w.weight0 > 0.00000001f ? w.boneIndex0 :
                        w.weight1 > 0.00000001f ? w.boneIndex1 :
                        w.weight2 > 0.00000001f ? w.boneIndex2 :
                        w.weight3 > 0.00000001f ? w.boneIndex3 : -1;
            if (first < 0)
            {
                CopyRest(vertex);
                return;
            }
            Vector4 reference = realQuaternions[first];
            Vector4 real = Vector4.zero, dual = Vector4.zero;
            Accumulate(w.boneIndex0, w.weight0, reference, ref real, ref dual);
            Accumulate(w.boneIndex1, w.weight1, reference, ref real, ref dual);
            Accumulate(w.boneIndex2, w.weight2, reference, ref real, ref dual);
            Accumulate(w.boneIndex3, w.weight3, reference, ref real, ref dual);
            float norm = real.magnitude;
            if (norm < 0.00000001f)
            {
                CopyRest(vertex);
                return;
            }
            real /= norm;
            dual /= norm;
            // Enforce the unit-DQ orthogonality constraint. Translation comes from
            // 2 * dual * conjugate(real), not from a blended matrix correction.
            dual -= real * Vector4.Dot(real, dual);
            Vector3 r = new Vector3(real.x, real.y, real.z);
            Vector3 d = new Vector3(dual.x, dual.y, dual.z);
            Vector3 translation = 2f * (real.w * d - dual.w * r + Vector3.Cross(r, d));
            Quaternion rotation = new Quaternion(real.x, real.y, real.z, real.w);
            vertices[vertex] = rotation * restVertices[vertex] + translation;
            if (hasNormals) normals[vertex] = (rotation * restNormals[vertex]).normalized;
            if (hasTangents)
            {
                Vector4 source = restTangents[vertex];
                Vector3 tangent = (rotation * new Vector3(source.x, source.y, source.z)).normalized;
                tangents[vertex] = new Vector4(tangent.x, tangent.y, tangent.z, source.w);
            }
        }

        private void Accumulate(int bone, float weight, Vector4 reference, ref Vector4 real, ref Vector4 dual)
        {
            if (weight <= 0.00000001f) return;
            // q and -q represent the same rotation; align both quaternion halves.
            if (Vector4.Dot(reference, realQuaternions[bone]) < 0f) weight = -weight;
            real += realQuaternions[bone] * weight;
            dual += dualQuaternions[bone] * weight;
        }

        private void SkinLinear(int vertex)
        {
            BoneWeight w = weights[vertex];
            Vector3 position = Vector3.zero, normal = Vector3.zero, tangent = Vector3.zero;
            float total = 0f;
            AddLinear(vertex, w.boneIndex0, w.weight0, ref position, ref normal, ref tangent, ref total);
            AddLinear(vertex, w.boneIndex1, w.weight1, ref position, ref normal, ref tangent, ref total);
            AddLinear(vertex, w.boneIndex2, w.weight2, ref position, ref normal, ref tangent, ref total);
            AddLinear(vertex, w.boneIndex3, w.weight3, ref position, ref normal, ref tangent, ref total);
            if (total <= 0.00000001f) { CopyRest(vertex); return; }
            vertices[vertex] = position / total;
            if (hasNormals) normals[vertex] = normal.normalized;
            if (hasTangents) tangents[vertex] = new Vector4(tangent.normalized.x, tangent.normalized.y, tangent.normalized.z, restTangents[vertex].w);
        }

        private void AddLinear(int vertex, int bone, float weight, ref Vector3 position, ref Vector3 normal, ref Vector3 tangent, ref float total)
        {
            if (weight <= 0.00000001f) return;
            Matrix4x4 matrix = skinMatrices[bone];
            position += matrix.MultiplyPoint3x4(restVertices[vertex]) * weight;
            if (hasNormals) normal += matrix.MultiplyVector(restNormals[vertex]) * weight;
            if (hasTangents)
            {
                Vector4 t = restTangents[vertex];
                tangent += matrix.MultiplyVector(new Vector3(t.x, t.y, t.z)) * weight;
            }
            total += weight;
        }

        private void CopyRest(int vertex)
        {
            vertices[vertex] = restVertices[vertex];
            if (hasNormals) normals[vertex] = restNormals[vertex];
            if (hasTangents) tangents[vertex] = restTangents[vertex];
        }

        /// <summary>Remove temporary output and restore the imported renderer.</summary>
        public void ClearPreview()
        {
            if (!initialized && runtimeMesh == null) return;
            if (sourceRenderer != null && initialized) sourceRenderer.enabled = previousSourceEnabled;
            if (outputObject != null)
            {
                // Disable immediately so a same-frame re-enable cannot display
                // both the old and new output during deferred runtime destruction.
                outputObject.SetActive(false);
                ReleaseObject(outputObject);
            }
            if (runtimeMesh != null) ReleaseObject(runtimeMesh);
            runtimeMesh = null;
            outputObject = null;
            outputFilter = null;
            outputRenderer = null;
            initialized = false;
            LastSampleUsedDualQuaternion = false;
        }

        private static void ReleaseObject(UnityEngine.Object value)
        {
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }
    }
}
