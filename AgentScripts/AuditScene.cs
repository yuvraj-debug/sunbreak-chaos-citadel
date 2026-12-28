using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using RicochetReaper;

var sb = new StringBuilder();
int totalR = 0;
var bad = new List<string>();
var shaders = new HashSet<string>();
foreach (var r in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
{
    totalR++;
    foreach (var m in r.sharedMaterials)
    {
        if (m == null) bad.Add(r.name + ":NULL");
        else
        {
            shaders.Add(m.shader != null ? m.shader.name : "NULL_SH");
            if (m.name.Contains("Default-Material") || (m.shader != null && m.shader.name.Contains("Error")))
                bad.Add(r.name + ":" + m.name);
        }
    }
}
var cam = Camera.main;
var uacd = cam != null ? cam.GetComponent<UniversalAdditionalCameraData>() : null;
var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
var vol = UnityEngine.Object.FindFirstObjectByType<Volume>();
var audio = GameAudio.Instance;
int nullClips = 0;
if (audio != null)
{
    foreach (var f in audio.GetType().GetFields())
    {
        if (f.FieldType == typeof(AudioClip) && f.GetValue(audio) == null) nullClips++;
    }
}
sb.AppendLine($"Renderers={totalR} Bad={bad.Count} [{string.Join(",", bad)}]");
sb.AppendLine($"Shaders=[{string.Join(", ", shaders)}]");
sb.AppendLine($"PostFX={uacd?.renderPostProcessing} HDR={urp?.supportsHDR} Quality={QualitySettings.GetQualityLevel()}/{QualitySettings.names.Length}");
sb.AppendLine($"VolProfile={vol?.sharedProfile?.name} Overrides={vol?.sharedProfile?.components?.Count}");
sb.AppendLine($"Skybox={RenderSettings.skybox?.name} Fog={RenderSettings.fog}");
sb.AppendLine($"NullAudioClips={nullClips} Phase={GameManager.Instance?.Phase}");
return sb.ToString();
