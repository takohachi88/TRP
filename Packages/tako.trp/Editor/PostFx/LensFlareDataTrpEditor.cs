using Trp.PostFx;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TrpEditor.PostFx
{
    [CustomEditor(typeof(LensFlareDataTrp))]
    public sealed class LensFlareDataTrpEditor : Editor
    {
        // UnityがProjectウィンドウのサムネイルを要求したときだけ描画する。
        public override Texture2D RenderStaticPreview(string assetPath, Object[] subAssets, int width, int height)
        {
            var data = (LensFlareDataTrp)target;
            if (!data || data.elements == null || data.elements.Length == 0 || width <= 0 || height <= 0)
                return null;

            var shader = Shader.Find("Hidden/Trp/PostFx/LensFlareDataDriven");
            if (!shader || !shader.isSupported)
                return null;

            var previous = RenderTexture.active;
            var preview = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            var material = CoreUtils.CreateEngineMaterial(shader);
            using var cmd = new CommandBuffer { name = "TRP Lens Flare Preview" };
            try
            {
                cmd.SetRenderTarget(preview);
                cmd.ClearRenderTarget(false, true, Color.black);
                ShaderUtil.SetAsyncCompilation(cmd, false);
                LensFlareCommonTrp.DrawStaticPreview(data, material, cmd, width, height);
                ShaderUtil.RestoreAsyncCompilation(cmd);

                // コマンド実行前の値を末尾に記録し、Scene ViewやGame Viewに設定を持ち越さない。
                cmd.SetGlobalVector("_ScaledScreenParams", Shader.GetGlobalVector("_ScaledScreenParams"));
                if (Shader.IsKeywordEnabled("FLARE_HAS_OCCLUSION"))
                    cmd.EnableShaderKeyword("FLARE_HAS_OCCLUSION");
                if (Shader.IsKeywordEnabled("FLARE_INVERSE_SDF"))
                    cmd.EnableShaderKeyword("FLARE_INVERSE_SDF");
                else
                    cmd.DisableShaderKeyword("FLARE_INVERSE_SDF");

                Graphics.ExecuteCommandBuffer(cmd);
                RenderTexture.active = preview;
                var thumbnail = new Texture2D(width, height, TextureFormat.RGB24, false);
                thumbnail.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                thumbnail.Apply(false);
                return thumbnail;
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(preview);
                CoreUtils.Destroy(material);
            }
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            var elements = serializedObject.FindProperty("elements");
            for (int i = 0; i < elements.arraySize; ++i)
            {
                var element = elements.GetArrayElementAtIndex(i);
                var type = element.FindPropertyRelative("flareType");
                using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
                {
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        element.isExpanded = EditorGUILayout.Foldout(element.isExpanded,
                            $"Element {i}  {type.enumDisplayNames[type.enumValueIndex]}", true);
                        using (new EditorGUI.DisabledScope(i == 0))
                            if (GUILayout.Button("↑", GUILayout.Width(26))) elements.MoveArrayElement(i, i - 1);
                        using (new EditorGUI.DisabledScope(i + 1 == elements.arraySize))
                            if (GUILayout.Button("↓", GUILayout.Width(26))) elements.MoveArrayElement(i, i + 1);
                        if (GUILayout.Button("−", GUILayout.Width(26)))
                        {
                            elements.DeleteArrayElementAtIndex(i);
                            break;
                        }
                    }
                    if (element.isExpanded)
                        DrawElement(element);
                }
            }

            // Unityの配列追加時に直前のElementの設定を複製しないよう初期値を明示する。
            if (GUILayout.Button("Add Element"))
            {
                elements.arraySize++;
                var added = elements.GetArrayElementAtIndex(elements.arraySize - 1);
                added.boxedValue = new LensFlareDataElementTrp();
                added.isExpanded = true;
            }
            serializedObject.ApplyModifiedProperties();
        }

        static void DrawElement(SerializedProperty element)
        {
            SerializedProperty Field(string name, string label = null)
            {
                var property = element.FindPropertyRelative(name);
                EditorGUILayout.PropertyField(property, label == null ? null : new GUIContent(label), true);
                return property;
            }

            Field("visible");
            var type = (LensFlareType)Field("flareType", "Type").intValue;
            if (type == LensFlareType.LensFlareDataTrp)
            {
                Field("lensFlareData");
                Field("flicker");
                return;
            }

            if (type == LensFlareType.Custom)
            {
                var material = Field("customMaterial", "Material").objectReferenceValue as Material;
                if (material && material.FindPass("TrpLensFlare") < 0)
                    EditorGUILayout.HelpBox("Material に TrpLensFlare パスが必要です。", MessageType.Warning);
            }
            else if (type == LensFlareType.Image)
            {
                Field("lensFlareTexture");
                Field("preserveAspectRatio");
            }
            else
            {
                Field("m_EdgeOffset", "Gradient");
                Field("m_FallOff", "Falloff");
                Field("inverseSDF", "Invert");
                if (type == LensFlareType.Polygon)
                {
                    Field("m_SideCount");
                    Field("m_SdfRoundness", "Roundness");
                }
                if (type == LensFlareType.Ring)
                {
                    Field("ringThickness");
                    Field("noiseAmplitude");
                    Field("noiseFrequency");
                    Field("noiseSpeed");
                }
            }

            EditorGUILayout.LabelField("Color", EditorStyles.boldLabel);
            Field("m_LocalIntensity", "Intensity");
            Field("tint");
            if (Field("tintColorType").intValue != 0)
                Field("tintGradient.m_Gradient", "Tint Gradient");
            Field("modulateByLightColor");
            if (type != LensFlareType.Custom)
                Field("blendMode");
            Field("flicker");
            Field("polar", "Polar LUT");

            EditorGUILayout.LabelField("Transform", EditorStyles.boldLabel);
            Field("position", "Starting Position");
            Field("positionOffset");
            Field("angularOffset");
            Field("translationScale");
            Field("sizeXY");
            Field("uniformScale");
            Field("rotation");
            Field("autoRotate");
            Field("shapeCutOffSpeed");
            Field("shapeCutOffRadius");
            if (Field("enableRadialDistortion").boolValue)
            {
                Field("targetSizeDistortion");
                Field("distortionCurve");
                Field("distortionRelativeToCenter");
            }

            if (type == LensFlareType.Ring || !Field("allowMultipleElement", "Multiple Elements").boolValue)
                return;
            Field("m_Count");
            Field("lengthSpread");
            Field("colorGradient");
            switch ((SRPLensFlareDistribution)Field("distribution").intValue)
            {
                case SRPLensFlareDistribution.Uniform:
                    Field("uniformAngle");
                    break;
                case SRPLensFlareDistribution.Random:
                    Field("seed");
                    Field("m_IntensityVariation");
                    Field("positionVariation");
                    Field("scaleVariation");
                    Field("rotationVariation");
                    break;
                default:
                    Field("positionCurve");
                    Field("scaleCurve");
                    Field("uniformAngleCurve");
                    break;
            }
        }
    }
}
