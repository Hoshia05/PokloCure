using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build.Player;

public class DevShortcutGuardTests
{
    [Test]
    public void ReleasePlayerScripts_DoNotContainThePlaytestShortcuts()
    {
        const string output = "Temp/ReleaseScriptCheck";
        var settings = new ScriptCompilationSettings
        {
            target = EditorUserBuildSettings.activeBuildTarget,
            group = BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget),
            options = ScriptCompilationOptions.None   // not a development build
        };
        var result = PlayerBuildInterface.CompilePlayerScripts(settings, output);
        Assert.IsTrue(result.assemblies.Any(a => a.EndsWith("Assembly-CSharp.dll")), "Release scripts did not compile");

        CollectionAssert.IsEmpty(result.assemblies.Where(a => a.Contains("Tests")), "Test code (and the balance lab) is in the release scripts");

        string names = Encoding.ASCII.GetString(File.ReadAllBytes(Path.Combine(output, "Assembly-CSharp.dll")));
        StringAssert.Contains("LevelUpReroll", names);   // control: member names are visible this way
        foreach (string member in new[] { "DevSkipToBossWave", "DevInvulnerable", "DevLevelUp", "DevHotkeys", "DevDamageDealt" })
            StringAssert.DoesNotContain(member, names);
    }
}
