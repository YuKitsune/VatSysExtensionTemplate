using System;
using System.Linq;
using Fallout.Common.IO;
using Fallout.Common.Tools.DotNet;
using Serilog;
using VatSysExtensions.Fallout;

// The normal vatSys plugin. vatSys loads it when it starts, without the vatSys Extension Host.
partial class Build
{
    const string ReleasePluginName = $"{ReleaseName}Plugin";

    // The project file gives the plugin build this assembly name
    const string PluginAssemblyFileName = $"{ReleaseName}Plugin.dll";
    const string DebugPluginName = $"{ReleaseName}Plugin - Debug";

    string PluginDirectoryName => Configuration == Configuration.Debug
        ? DebugPluginName
        : ReleasePluginName;

    AbsolutePath PluginBuildOutputDirectory => TemporaryDirectory / "build" / "plugin";

    // The release uploads the zip file in this directory
    AbsolutePath PluginPackageDirectory => TemporaryDirectory / "package" / "plugin";
    AbsolutePath PluginZipPath => PluginPackageDirectory / $"{ReleaseName}Plugin.{GetVersion()}.zip";

    // Builds the extension as a plugin. The PLUGIN symbol adds the Plugin class.
    void CompilePlugin(AbsolutePath vatSysExePath, string version)
    {
        DotNetTasks.DotNetBuild(s => s
            .SetProjectFile(ExtensionProjectPath)
            .SetConfiguration(Configuration)
            .SetOutputDirectory(PluginBuildOutputDirectory)
            .SetProperty("VatSysExePath", vatSysExePath)
            .SetProperty("BuildAsPlugin", true)

            // Do not set the assembly version. The SDK makes it from the version. If the build or the project sets it,
            // the XAML compiler adds it to the pack URIs of the views, and WPF can read the XAML of another build that
            // has the same assembly version (for example, two debug builds). The file version cannot have a pre-release
            // label or build metadata.
            .SetVersion(version)
            .SetFileVersion(version.Split('-', '+')[0])
            .SetInformationalVersion(version));

        // The VatSysExtensions.Hosting package copies extension.json to the output directory.
        // The plugin build must not contain it otherwise the Extension Host will think it's an extension.
        (PluginBuildOutputDirectory / ExtensionBuildTasks.ManifestFileName).DeleteFile();
    }

    // Packages the plugin into the zip file
    void PackagePlugin()
    {
        var unblockDllsScript = RootDirectory / "unblock-dlls.bat";
        var changelog = RootDirectory / "CHANGELOG.md";

        PluginPackageDirectory.CreateOrCleanDirectory();
        foreach (var absolutePath in PluginBuildOutputDirectory.GetFiles().Where(f => f.Extension != ".pdb"))
        {
            absolutePath.CopyToDirectory(PluginPackageDirectory, ExistsPolicy.MergeAndOverwrite);
        }

        unblockDllsScript.CopyToDirectory(PluginPackageDirectory, ExistsPolicy.FileOverwrite);

        // release-please makes the changelog with the first release
        if (changelog.FileExists())
        {
            changelog.CopyToDirectory(PluginPackageDirectory, ExistsPolicy.FileOverwrite);
        }
        else
        {
            Log.Warning("Changelog not found (will be skipped): {Changelog}", changelog);
        }

        if (GetVersion() is { } version)
        {
            (PluginPackageDirectory / "version.txt").WriteAllText(version);
        }

        Log.Information("Packaging {OutputDirectory} to {ZipPath}", PluginPackageDirectory, PluginZipPath);
        PluginPackageDirectory.ZipTo(PluginZipPath);
    }

    void InstallPluginInternal()
    {
        var pluginDirectory = ExtensionBuildTasks.GetPluginsDirectory(ProfileName) / PluginDirectoryName;
        try
        {
            pluginDirectory.CreateOrCleanDirectory();
            foreach (var file in PluginBuildOutputDirectory.GetFiles())
            {
                file.CopyToDirectory(pluginDirectory, ExistsPolicy.MergeAndOverwrite);
            }
        }
        catch (UnauthorizedAccessException ex)
        {
            // Usually, the plugins directory for all the profiles is in Program Files
            throw new UnauthorizedAccessException(
                $"Cannot change {pluginDirectory}: {ex.Message} Run the build again as an administrator, or set " +
                "--profile-name to install the plugin to a profile.",
                ex);
        }

        Log.Information("Plugin installed to {PluginDirectory}", pluginDirectory);
    }

    void UninstallPlugin()
    {
        var pluginsDirectory = ExtensionBuildTasks.GetPluginsDirectory(ProfileName);
        foreach (var pluginDirectory in new[] { pluginsDirectory / DebugPluginName, pluginsDirectory / ReleasePluginName })
        {
            try
            {
                pluginDirectory.DeleteDirectory();
            }
            catch (UnauthorizedAccessException ex)
            {
                // Usually, the plugins directory for all the profiles is in Program Files
                throw new UnauthorizedAccessException(
                    $"Cannot change {pluginDirectory}: {ex.Message} Run the build again as an administrator, or set " +
                    "--profile-name to uninstall the plugin from a profile.",
                    ex);
            }
        }
    }
}
