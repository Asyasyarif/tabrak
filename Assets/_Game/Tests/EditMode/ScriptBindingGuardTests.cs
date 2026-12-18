using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace RoadCombat.Tests.EditMode
{
    /// <summary>
    /// Guard for the round-13 player crash: a MonoBehaviour declared in a file whose name does
    /// not match its class (TargetRegistry lived in Targeting.cs) cannot be bound to a scene by
    /// Unity. The scene then stores an embedded MonoScript ("script attached ... is missing"),
    /// the editor still opens it, but the built player cannot resolve the managed type tree and
    /// aborts loading levelN with "Position out of bounds!". These tests fail in the editor if
    /// that pattern or an unbound scene component returns.
    /// </summary>
    public class ScriptBindingGuardTests
    {
        private static readonly Regex ClassDeclaration = new Regex(
            @"\b(?<abstract>abstract\s+)?class\s+(?<name>\w+)\s*:\s*(?<bases>[^{]+)\{",
            RegexOptions.Singleline);

        private static readonly Regex MonoBehaviourDoc = new Regex(
            @"--- !u!114 &-?\d+\r?\nMonoBehaviour:\r?\n(?<body>.*?)(?=\r?\n--- !u!|\z)",
            RegexOptions.Singleline);

        private static readonly Regex ScriptLine = new Regex(
            @"m_Script:\s*\{fileID:\s*(?<fileId>-?\d+)(?:,\s*guid:\s*(?<guid>[0-9a-f]+))?",
            RegexOptions.Singleline);

        private static readonly Regex ClassIdentifier = new Regex(
            @"m_EditorClassIdentifier:\s*(?<value>[^\r\n]*)",
            RegexOptions.Singleline);

        [Test]
        public void RuntimeScripts_EveryConcreteMonoBehaviourLivesInFileNamedAfterItsClass()
        {
            string root = Path.Combine(Application.dataPath, "_Game", "Scripts");
            Assert.That(Directory.Exists(root), Is.True, root + " missing");
            var offenders = new List<string>();
            int checkedClasses = 0;
            foreach (string file in Directory.GetFiles(root, "*.cs", SearchOption.AllDirectories))
            {
                string text = File.ReadAllText(file);
                foreach (Match m in ClassDeclaration.Matches(text))
                {
                    string bases = m.Groups["bases"].Value;
                    if (!Regex.IsMatch(bases, @"\bMonoBehaviour\b")) continue;
                    if (m.Groups["abstract"].Success) continue;
                    checkedClasses++;
                    string className = m.Groups["name"].Value;
                    string fileName = Path.GetFileNameWithoutExtension(file);
                    if (!string.Equals(className, fileName, StringComparison.Ordinal))
                    {
                        offenders.Add(file.Replace('\\', '/') + " declares MonoBehaviour '" + className + "'");
                    }
                }
            }
            Assert.That(checkedClasses, Is.GreaterThan(10), "guard must actually scan the runtime MonoBehaviours");
            Assert.That(offenders, Is.Empty,
                "MonoBehaviour file name must match class name or Unity serializes it as a missing script: "
                + string.Join("; ", offenders));
        }

        [Test]
        public void BuildScenes_EveryMonoBehaviourReferencesItsOwnScriptFile()
        {
            string projectRoot = Path.GetDirectoryName(Application.dataPath);
            var scenes = EditorBuildSettings.scenes;
            Assert.That(scenes, Is.Not.Empty, "no build scenes configured");
            int checkedComponents = 0;
            var offenders = new List<string>();
            foreach (EditorBuildSettingsScene scene in scenes)
            {
                if (!scene.enabled) continue;
                string scenePath = Path.Combine(projectRoot, scene.path);
                string yaml = File.ReadAllText(scenePath);
                if (Regex.IsMatch(yaml, @"(?m)^MonoScript:"))
                {
                    offenders.Add(scene.path + " contains an embedded MonoScript object");
                }
                foreach (Match doc in MonoBehaviourDoc.Matches(yaml))
                {
                    string body = doc.Groups["body"].Value;
                    checkedComponents++;
                    Match script = ScriptLine.Match(body);
                    if (!script.Success || !script.Groups["guid"].Success
                        || script.Groups["fileId"].Value != "11500000")
                    {
                        offenders.Add(scene.path + " has a MonoBehaviour without an external script reference");
                        continue;
                    }
                    string guid = script.Groups["guid"].Value;
                    string scriptPath = AssetDatabase.GUIDToAssetPath(guid);
                    if (string.IsNullOrEmpty(scriptPath) || !scriptPath.EndsWith(".cs", StringComparison.Ordinal))
                    {
                        offenders.Add(scene.path + " references unknown script guid " + guid);
                        continue;
                    }
                    string expectedClass = Path.GetFileNameWithoutExtension(scriptPath);
                    Match identifier = ClassIdentifier.Match(body);
                    string identifierValue = identifier.Success ? identifier.Groups["value"].Value : string.Empty;
                    int lastDot = identifierValue.LastIndexOf('.');
                    string actualClass = lastDot >= 0 ? identifierValue.Substring(lastDot + 1) : identifierValue;
                    if (!string.Equals(actualClass, expectedClass, StringComparison.Ordinal))
                    {
                        offenders.Add(scene.path + " binds " + scriptPath + " to class '" + actualClass + "'");
                    }
                }
            }
            Assert.That(checkedComponents, Is.GreaterThan(50), "guard must actually scan the scene MonoBehaviours");
            Assert.That(offenders, Is.Empty,
                "scene components must reference a script file whose class matches: " + string.Join("; ", offenders));
        }
    }
}
