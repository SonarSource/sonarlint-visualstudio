namespace SonarLint.VisualStudio.Core.UnitTests;

[TestClass]
public class PluginInfoTests
{
    [TestMethod]
    public void PluginInfo_NullKey_ThrowsException()
    {
        Action act = () => new PluginInfo(null);
        act.Should().ThrowExactly<ArgumentNullException>().And.ParamName.Should().Be("pluginKey");
    }

    [TestMethod]
    [DataRow("csharp", true)]
    [DataRow("vbnet", false)]
    public void PluginInfo_InitializesParameters(string key, bool isEnabled)
    {
        var pluginInfo = new PluginInfo(key, isEnabled);

        pluginInfo.Key.Should().Be(key);
        pluginInfo.IsEnabledForAnalysis.Should().Be(isEnabled);
    }

    [TestMethod]
    public void PluginInfo_IsEnabledDefaultsToTrue()
    {
        var pluginInfo = new PluginInfo("csharp");

        pluginInfo.IsEnabledForAnalysis.Should().Be(true);
    }
}
