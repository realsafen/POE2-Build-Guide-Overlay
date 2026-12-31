using System.Reflection;

[assembly: AssemblyVersion(BuildGuide.Made.Version)]
[assembly: AssemblyFileVersion(BuildGuide.Made.Version)]

namespace BuildGuide
{
    /// <summary>Which version this is and where its updates come from ("owner/repository"). GitHub writes this file anew for every release (tools/release.py). Built on a PC it stays as it is here.</summary>
    static class Made
    {
        public const string Version = "1.0.2", Source = "realsafen/POE2-Build-Guide-Overlay";
        public const string Built = "";      // when, UTC. What came from the page before that is older than the builds inside. "" on a PC
    }
}
