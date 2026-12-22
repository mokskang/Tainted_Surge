using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// Adds the "Skill test" box to the top of SkillUpgradeUI's Inspector: a
/// tick box for every skill's Lv 5 and for every Lv 5 branch. What is
/// ticked is given the moment Play starts (or at once, when ticked while
/// playing), so an effect or a number can be checked without levelling up
/// to it. The ticks are saved with the scene.
[CustomEditor(typeof(SkillUpgradeUI))]
public class SkillUpgradeUIEditor : Editor
{
    private static bool open = true;
    private static bool showPassives;

    private static readonly Color FastColor = new Color(1f, 0.55f, 0.5f);
    private static readonly Color SustainableColor = new Color(0.55f, 1f, 0.6f);
    private static readonly Color NeutralColor = new Color(0.85f, 0.85f, 0.85f);

    public override void OnInspectorGUI()
    {
        DrawTestBox((SkillUpgradeUI)target);
        EditorGUILayout.Space();
        DrawDefaultInspector();
    }

    private void DrawTestBox(SkillUpgradeUI ui)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        int ticked = ui.testPicks != null ? ui.testPicks.Count : 0;
        open = EditorGUILayout.Foldout(open, "Skill test" + (ui.testSkills && ticked > 0 ? "   (" + ticked + " ticked - ON)" : ""), true, EditorStyles.foldoutHeader);
        if (!open)
        {
            EditorGUILayout.EndVertical();
            return;
        }

        EditorGUI.BeginChangeCheck();
        bool on = EditorGUILayout.ToggleLeft("Give the ticked skills when Play starts", ui.testSkills);
        bool pollution = EditorGUILayout.ToggleLeft("Also apply their pollution changes", ui.testPollution);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(ui, "Skill test");
            ui.testSkills = on;
            ui.testPollution = pollution;
            EditorUtility.SetDirty(ui);
        }

        EditorGUILayout.HelpBox("A ticked skill starts at Lv 5; a ticked branch is chosen for it. Ticking while playing gives it at once; "
                              + "unticking needs Play restarted. A skill takes one branch per run. Editor and development builds only.", MessageType.None);

        using (new EditorGUI.DisabledScope(!ui.testSkills))
        {
            SkillUpgradeUI.SkillOption[] skills = ui.SkillListForEditor();
            var picks = new HashSet<string>(ui.testPicks ?? new List<string>());
            bool changed = false;

            EditorGUILayout.LabelField("Skills with Lv 5 branches", EditorStyles.boldLabel);
            foreach (var skill in skills)
            {
                if (skill.branches == null || skill.branches.Length == 0) continue;

                EditorGUILayout.LabelField(skill.skillName, EditorStyles.miniBoldLabel);
                EditorGUI.indentLevel++;
                foreach (var branch in skill.branches)
                {
                    string key = SkillUpgradeUI.TestKey(skill, branch);
                    bool was = picks.Contains(key);
                    bool now = Toggle(branch.branchName + "   [" + branch.category + "]", branch.description, was, ColorOf(branch.category));
                    if (now == was) continue;
                    changed = true;
                    // One branch a skill: ticking one unticks its others.
                    foreach (var other in skill.branches) picks.Remove(SkillUpgradeUI.TestKey(skill, other));
                    if (now) picks.Add(key);
                }
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space();
            showPassives = EditorGUILayout.Foldout(showPassives, "Other skills (Lv 5 and its MAX bonus)", true);
            if (showPassives)
            {
                EditorGUI.indentLevel++;
                foreach (var skill in skills)
                {
                    if (skill.branches != null && skill.branches.Length > 0) continue;

                    string key = SkillUpgradeUI.TestKey(skill);
                    bool was = picks.Contains(key);
                    string label = skill.skillName + "   [" + skill.category + "]" + (skill.group != null ? "   (" + skill.group + ")" : "");
                    bool now = Toggle(label, skill.description + (string.IsNullOrEmpty(skill.maxBonus) ? "" : "\nMAX: " + skill.maxBonus), was, ColorOf(skill.category));
                    if (now == was) continue;
                    changed = true;
                    if (now)
                    {
                        picks.Add(key);
                        // The two halves of a pair share one level: only one of them can be the one taken.
                        if (skill.pair != null)
                            picks.Remove(SkillUpgradeUI.TestKey(skill.pair.fast == skill ? skill.pair.sustainable : skill.pair.fast));
                    }
                    else picks.Remove(key);
                }
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("Untick all") && picks.Count > 0)
            {
                picks.Clear();
                changed = true;
            }

            if (changed)
            {
                Undo.RecordObject(ui, "Skill test");
                ui.testPicks = new List<string>(picks);
                ui.testPicks.Sort();
                EditorUtility.SetDirty(ui);
            }
        }

        EditorGUILayout.EndVertical();
    }

    private static bool Toggle(string label, string tooltip, bool value, Color color)
    {
        Color before = GUI.contentColor;
        GUI.contentColor = color;
        bool result = EditorGUILayout.ToggleLeft(new GUIContent(label, tooltip), value);
        GUI.contentColor = before;
        return result;
    }

    private static Color ColorOf(SkillUpgradeUI.Category category)
    {
        switch (category)
        {
            case SkillUpgradeUI.Category.Fast: return FastColor;
            case SkillUpgradeUI.Category.Sustainable: return SustainableColor;
            default: return NeutralColor;
        }
    }
}
