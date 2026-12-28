using System.Collections.Generic;
using UnityEngine;

namespace RicochetReaper
{
    /// <summary>
    /// Crisp multi-bounce laser sightline showing the EXACT optical bank path before throwing!
    /// Shifts segment colors from Amber (Bank 0) → Cyan (Bank 1) → Gold (Bank 2) → Supernova (3+)!
    /// </summary>
    public class AimLineRenderer : MonoBehaviour
    {
        public int maxPreviewSegments = 4;
        public float maxSegmentLength = 34f;
        public float lineWidth = 0.14f;
        public Material lineMaterial;

        readonly List<LineRenderer> _segments = new();
        readonly List<GameObject> _nodes = new();

        void Awake()
        {
            Shader sh = Shader.Find("Sprites/Default");
            if (lineMaterial == null && sh != null)
                lineMaterial = new Material(sh);

            for (int i = 0; i < maxPreviewSegments; i++)
            {
                var go = new GameObject($"AimSeg_{i}");
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.positionCount = 2;
                lr.startWidth = lineWidth * (1f - i * 0.14f);
                lr.endWidth = lineWidth * (0.85f - i * 0.14f);
                lr.useWorldSpace = true;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.sharedMaterial = lineMaterial;
                _segments.Add(lr);

                var node = GameObject.CreatePrimitive(PrimitiveType.Quad);
                node.name = $"AimNode_{i}";
                var col = node.GetComponent<Collider>();
                if (col != null) Destroy(col);
                node.transform.SetParent(transform, false);
                node.transform.localScale = Vector3.one * 0.24f;
                node.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var mr = node.GetComponent<MeshRenderer>();
                if (mr != null && lineMaterial != null)
                {
                    var m = new Material(lineMaterial);
                    m.color = Palette.Bank2Gold;
                    mr.sharedMaterial = m;
                }
                node.SetActive(false);
                _nodes.Add(node);
            }
        }

        public void SetVisible(bool visible)
        {
            for (int i = 0; i < _segments.Count; i++)
            {
                if (!visible)
                {
                    _segments[i].enabled = false;
                    _nodes[i].SetActive(false);
                }
            }
        }

        public void UpdatePrediction(Vector3 startPos, Vector3 initialDir, int startingBank, int maxBounces)
        {
            Vector3 origin = startPos;
            Vector3 dir = new Vector3(initialDir.x, 0f, initialDir.z).normalized;
            int segCount = Mathf.Clamp(Mathf.Min(maxPreviewSegments, maxBounces + 1), 1, _segments.Count);

            for (int i = 0; i < _segments.Count; i++)
            {
                if (i >= segCount)
                {
                    _segments[i].enabled = false;
                    _nodes[i].SetActive(false);
                    continue;
                }

                float bestDist = maxSegmentLength;
                Vector3 hitNormal = -dir;
                bool hitBounce = false;
                var hits = Physics.SphereCastAll(origin, 0.32f, dir, maxSegmentLength, ~0, QueryTriggerInteraction.Ignore);
                for (int h = 0; h < hits.Length; h++)
                {
                    if (hits[h].distance < 0.15f) continue;
                    if (hits[h].collider.GetComponentInParent<MirrorSurface>() == null) continue;
                    if (hits[h].distance < bestDist)
                    {
                        bestDist = hits[h].distance;
                        hitNormal = hits[h].normal;
                        hitBounce = true;
                    }
                }

                Vector3 end = origin + dir * bestDist;
                Color c = Palette.BankColor(startingBank + i);
                float alpha = i == 0 ? 0.78f : (i == 1 ? 0.68f : 0.45f);
                var lr = _segments[i];
                lr.enabled = true;
                lr.SetPosition(0, origin);
                lr.SetPosition(1, end);
                lr.startColor = Palette.WithAlpha(c, alpha);
                lr.endColor = Palette.WithAlpha(c, alpha * 0.5f);

                _nodes[i].SetActive(hitBounce);
                if (hitBounce)
                {
                    _nodes[i].transform.position = end;
                    _nodes[i].transform.Rotate(Vector3.up, Time.unscaledDeltaTime * 220f, Space.World);
                    hitNormal.y = 0f;
                    dir = Vector3.Reflect(dir, hitNormal.normalized).normalized;
                    origin = end + dir * 0.08f;
                }
                else
                {
                    for (int k = i + 1; k < _segments.Count; k++)
                    {
                        _segments[k].enabled = false;
                        _nodes[k].SetActive(false);
                    }
                    break;
                }
            }
        }
    }
}
