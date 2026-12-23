using Trp;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;

namespace TrpEditor
{
	/// <summary>TRP Assetの設定を表示しする。</summary>
	[CustomEditor(typeof(TrpAsset))]
	public sealed class TrpAssetEditor : Editor
	{
		private SerializedProperty _commonSettings;

		private void OnEnable()
		{
			_commonSettings = serializedObject.FindProperty("_commonSettings");
			if (_commonSettings == null) return;

			_commonSettings.isExpanded = true;
			SerializedProperty shadowSettings = _commonSettings.FindPropertyRelative("_shadowSettings");
			if (shadowSettings != null) shadowSettings.isExpanded = true;
		}

		public override void OnInspectorGUI()
		{
			serializedObject.Update();

			if (_commonSettings != null)
			{
				_commonSettings.isExpanded = EditorGUILayout.Foldout(
					_commonSettings.isExpanded,
					_commonSettings.displayName,
					true);
				if (_commonSettings.isExpanded)
				{
					EditorGUI.indentLevel++;
					DrawCommonSettings(_commonSettings);
					EditorGUI.indentLevel--;
				}
			}

			DrawPropertiesExcluding(serializedObject, "m_Script", "_commonSettings");
			serializedObject.ApplyModifiedProperties();
		}

		private void DrawCommonSettings(SerializedProperty commonSettings)
		{
			SerializedProperty property = commonSettings.Copy();
			SerializedProperty end = property.GetEndProperty();
			bool enterChildren = true;
			while (property.NextVisible(enterChildren) && !SerializedProperty.EqualContents(property, end))
			{
				enterChildren = false;
				if (property.depth != commonSettings.depth + 1) continue;

				if (property.name == "_shadowSettings")
				{
					DrawShadowSettings(property);
				}
				else
				{
					EditorGUILayout.PropertyField(property, true);
				}
			}
		}

		private void DrawShadowSettings(SerializedProperty shadowSettings)
		{
			shadowSettings.isExpanded = EditorGUILayout.Foldout(
				shadowSettings.isExpanded,
				shadowSettings.displayName,
				true);
			if (!shadowSettings.isExpanded) return;

			using (new EditorGUI.IndentLevelScope())
			{
				DrawMapSize(shadowSettings.FindPropertyRelative(nameof(ShadowSettings.DirectionalShadowMapSize)), "Directional Map Size");
				DrawMapSize(shadowSettings.FindPropertyRelative(nameof(ShadowSettings.PunctualShadowMapSize)), "Punctual Map Size");
			}
		}

		private static void DrawMapSize(SerializedProperty property, string label)
		{
			ShadowSettings.MapSize value = (ShadowSettings.MapSize)property.intValue;
			property.intValue = (int)(ShadowSettings.MapSize)EditorGUILayout.EnumPopup(label, value);
		}
	}
}
