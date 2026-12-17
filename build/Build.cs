using System;
using System.IO;
using System.Linq;
using System.Runtime.Versioning;
using System.Threading.Tasks;
using Fallout.Common;
using Fallout.Common.CI.GitHubActions;
using Fallout.Common.Git;
using Fallout.Common.IO;
using Fallout.Common.Tools.DotNet;
using Fallout.Common.Tools.GitHub;
using Fallout.Common.Tools.ILRepack;
using Octokit;
using Serilog;
using VatSysExtensions.Fallout;

[SupportedOSPlatform("Windows")]
[GitHubActions(
    "build",
    GitHubActionsImage.WindowsLatest,
    OnPushBranches = ["main"],
    OnPullRequestBranches = ["main"],
    InvokedTargets = [nameof(Compile), nameof(Test)],
    FetchDepth = 0)]
// The release-please workflow starts this workflow on the release tag, after it creates the release. A tag that
// GITHUB_TOKEN pushes does not start other workflows, but a workflow dispatch does.
[GitHubActions(
    "release",
    GitHubActionsImage.WindowsLatest,
    On = [GitHubActionsTrigger.WorkflowDispatch],
    InvokedTargets = [nameof(Release)],
    ImportSecrets = [nameof(GitHubToken)],
    EnableGitHubToken = true,
    FetchDepth = 0,
    WritePermissions = [GitHubActionsPermissions.Contents])]
partial class Build : FalloutBuild
{
    /// Support plugins are available for:
    ///   - JetBrains ReSharper        https://nuke.build/resharper
    ///   - JetBrains Rider            https://nuke.build/rider
    ///   - Microsoft VisualStudio     https://nuke.build/visualstudio
    ///   - Microsoft VSCode           https://nuke.build/vscode

    public static int Main () => Execute<Build>();

    [Parameter("Configuration to build - Default is 'Debug' (local) or 'Release' (server)")]
    readonly Configuration Configuration = IsLocalBuild ? Configuration.Debug : Configuration.Release;

    [Parameter("The name of the vatSys profile to install the extension to. If empty, the extension is installed for all the profiles (usually in Program Files).")]
    readonly string ProfileName;

    [Parameter("Install the plugin build, in place of the extension build")]
    readonly bool InstallAsPlugin;

    [Parameter("Path to vatSys.exe. If empty, the build downloads vatSys.")]
    readonly AbsolutePath VatSysExePath;

    [Parameter("GitHub token for uploading the extension and the plugin to the release")]
    [Secret]
    readonly string GitHubToken;

    [GitRepository]
    readonly GitRepository GitRepository;

    [Parameter("Version to use instead of the version in version.txt (e.g. 1.0.0-rc1)")]
    readonly string ForceVersion;

    const string ReleaseExtensionName = "MyExtension";
    const string DebugExtensionName = "MyExtension - Debug";
    const string ExtensionAssemblyFileName = "MyExtension.dll";

    // ILRepack does not merge these assemblies into the extension assembly
    static readonly string[] RepackExcludedAssemblyFileNames =
    [
        // Harmony must stay a separate assembly. Do not merge it into the extension assembly.
        // "0Harmony.dll",
    ];

    string ExtensionDirectoryName => Configuration == Configuration.Debug ? DebugExtensionName : ReleaseExtensionName;

    AbsolutePath ExtensionProjectPath => RootDirectory / "source" / "MyExtension" / "MyExtension.csproj";
    AbsolutePath TestsProjectPath => RootDirectory / "source" / "MyExtension.Tests" / "MyExtension.Tests.csproj";

    // The project builds as a vatSys extension, and as a normal vatSys plugin
    AbsolutePath ExtensionBuildOutputDirectory => TemporaryDirectory / "build" / "extension";
    AbsolutePath PluginBuildOutputDirectory => TemporaryDirectory / "build" / "plugin";

    // The files that the release uploads: the .vsext package of the extension, and the zip file of the plugin
    AbsolutePath PackageOutputDirectory => TemporaryDirectory / "package";
    AbsolutePath PluginPackageDirectory => TemporaryDirectory / "package-plugin";

    // A build without a version uses the short commit hash, so that you can find the commit of the package
    string ShortCommit => GitRepository.Commit[..7];
    AbsolutePath PluginZipPath => PackageOutputDirectory / $"MyExtension.{GetVersion() ?? ShortCommit}.zip";

    // release-please keeps the release version in this file
    AbsolutePath VersionFilePath => RootDirectory / "version.txt";

    Target Compile => _ => _
        .Executes(async () =>
        {
            var version = GetVersion();
            var vatSysExePath = await GetVatSysExePath();
            Log.Information(
                "Building version {Version} with configuration {Configuration}",
                version ?? "(none)",
                Configuration);

            CompileExtensionBuild(vatSysExePath, version);
            CompilePluginBuild(vatSysExePath, version);
        });

    Target Repack => _ => _
        .DependsOn(Compile)
        .Executes(() =>
        {
            RepackAssembly(ExtensionBuildOutputDirectory);
            RepackAssembly(PluginBuildOutputDirectory);
        });

    Target Test => _ => _
        .Executes(() =>
        {
            Log.Information("Running tests");
            DotNetTasks.DotNetTest(s => s
                .SetProjectFile(TestsProjectPath)
                .SetConfiguration(Configuration));
        });

    Target Uninstall => _ => _
        .Executes(() =>
        {
            ExtensionBuildTasks.Uninstall(DebugExtensionName, ProfileName);
            ExtensionBuildTasks.Uninstall(ReleaseExtensionName, ProfileName);
        });

    // Installs the extension, or the plugin. Do not install both, because vatSys would run the extension two times.
    Target Install => _ => _
        .DependsOn(Repack)
        .DependsOn(Uninstall)
        .Executes(() =>
        {
            if (!InstallAsPlugin)
            {
                ExtensionBuildTasks.Install(ExtensionBuildOutputDirectory, ExtensionDirectoryName, ProfileName);
                return;
            }

            var pluginDirectory = ExtensionBuildTasks.GetPluginsDirectory(ProfileName) / ExtensionDirectoryName;
            try
            {
                pluginDirectory.CreateOrCleanDirectory();
                foreach (var file in PluginBuildOutputDirectory.GetFiles())
                    file.CopyToDirectory(pluginDirectory, ExistsPolicy.MergeAndOverwrite);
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
        });

    Target Package => _ => _
        .DependsOn(Repack)
        .DependsOn(Test)
        .Requires(() => Configuration == Configuration.Release)
        .Executes(() =>
        {
            PackageOutputDirectory.CreateOrCleanDirectory();

            // The extension. A build without a version gets the short commit hash as build metadata.
            ExtensionBuildTasks.Pack(
                ExtensionBuildOutputDirectory,
                PackageOutputDirectory,
                GetVersion() ?? $"0.0.0+{ShortCommit}");

            // The plugin
            var unblockDllsScript = RootDirectory / "unblock-dlls.bat";
            var changelog = RootDirectory / "CHANGELOG.md";

            PluginPackageDirectory.CreateOrCleanDirectory();
            foreach (var absolutePath in PluginBuildOutputDirectory.GetFiles().Where(f => f.Extension != ".pdb"))
                absolutePath.CopyToDirectory(PluginPackageDirectory, ExistsPolicy.MergeAndOverwrite);

            unblockDllsScript.CopyToDirectory(PluginPackageDirectory, ExistsPolicy.FileOverwrite);

            // release-please makes the changelog with the first release
            if (changelog.FileExists())
                changelog.CopyToDirectory(PluginPackageDirectory, ExistsPolicy.FileOverwrite);
            else
                Log.Warning("Changelog not found (will be skipped): {Changelog}", changelog);

            if (GetVersion() is { } version)
                (PluginPackageDirectory / "version.txt").WriteAllText(version);

            Log.Information("Packaging {OutputDirectory} to {ZipPath}", PluginPackageDirectory, PluginZipPath);
            PluginPackageDirectory.ZipTo(PluginZipPath);
        });

    Target Release => _ => _
        .DependsOn(Package)
        .Requires(() => GitHubToken)
        .Requires(() => GitRepository)
        .Requires(() => Configuration == Configuration.Release)
        .Executes(async () =>
        {
            var version = GetVersion();
            Assert.NotNull(version, "A release needs a version. Run the release on main or on a release tag, or set --force-version");
            var tagName = $"v{version}";

            // release-please creates the release. This target only uploads the extension and the plugin to it.
            Log.Information("Finding GitHub release {TagName}", tagName);

            var credentials = new Credentials(GitHubToken);
            var githubClient = new GitHubClient(new ProductHeaderValue("nuke-build"))
            {
                Credentials = credentials
            };

            var repositoryOwner = GitRepository.GetGitHubOwner();
            var repositoryName = GitRepository.GetGitHubName();

            var release = await githubClient.Repository.Release.Get(repositoryOwner, repositoryName, tagName);
            Log.Information("Release found: {ReleaseUrl}", release.HtmlUrl);

            // The .vsext package is a zip file too
            foreach (var packagePath in PackageOutputDirectory.GetFiles())
            {
                using var packageStream = File.OpenRead(packagePath);
                var assetUpload = new ReleaseAssetUpload
                {
                    FileName = packagePath.Name,
                    ContentType = "application/zip",
                    RawData = packageStream
                };

                var asset = await githubClient.Repository.Release.UploadAsset(release, assetUpload);
                Log.Information("Asset uploaded: {AssetUrl}", asset.BrowserDownloadUrl);
            }
        });

    // Builds the vatSys extension
    void CompileExtensionBuild(AbsolutePath vatSysExePath, string version)
    {
        DotNetTasks.DotNetBuild(s => SetVersions(s
            .SetProjectFile(ExtensionProjectPath)
            .SetConfiguration(Configuration)
            .SetOutputDirectory(ExtensionBuildOutputDirectory)
            .SetProperty("VatSysExePath", vatSysExePath), version));
    }

    // Builds the normal vatSys plugin. The PLUGIN symbol adds the Plugin class.
    void CompilePluginBuild(AbsolutePath vatSysExePath, string version)
    {
        DotNetTasks.DotNetBuild(s => SetVersions(s
            .SetProjectFile(ExtensionProjectPath)
            .SetConfiguration(Configuration)
            .SetOutputDirectory(PluginBuildOutputDirectory)
            .SetProperty("VatSysExePath", vatSysExePath)
            .SetProperty("BuildAsPlugin", true)
            // The plugin build has its own obj directory, so that the two builds do not use the files of each other
            .SetProperty("IntermediateOutputPath", @"obj\Plugin\"), version));

        // The VatSysExtensions.Hosting package copies extension.json to the output directory. The plugin build must not
        // contain it: in a vatSys plugins directory, the extension host would also load the plugin as an extension.
        (PluginBuildOutputDirectory / ExtensionBuildTasks.ManifestFileName).DeleteFile();
    }

    // Without a version, the assembly keeps the version in the project file. Do not set the assembly version. The SDK
    // makes it from the version. If the build or the project sets it, the XAML compiler adds it to the pack URIs of the
    // views, and WPF can read the XAML of another build that has the same assembly version (for example, two debug
    // builds).
    static DotNetBuildSettings SetVersions(DotNetBuildSettings settings, string version)
    {
        if (version is null)
            return settings;

        // The file version cannot have a pre-release label or build metadata
        var majorMinorPatch = version.Split('-', '+')[0];
        return settings
            .SetVersion(version)
            .SetFileVersion(majorMinorPatch)
            .SetInformationalVersion(version);
    }

    // Merges MyExtension.Core and all the other dependencies into the extension assembly, and deletes the merged files
    void RepackAssembly(AbsolutePath outputDirectory)
    {
        var mainAssembly = outputDirectory / ExtensionAssemblyFileName;
        var assembliesToMerge = outputDirectory
            .GlobFiles("*.dll")
            .Except([mainAssembly, ..RepackExcludedAssemblyFileNames.Select(f => outputDirectory / f)])
            .ToArray();

        if (!mainAssembly.FileExists())
            throw new Exception($"Main assembly not found: {mainAssembly}");

        if (assembliesToMerge.Length == 0)
        {
            Log.Information("No assemblies found to repack, skipping");
            return;
        }

        // Do not internalize: the extension host finds the VatSysExtensions.Hosting types by their public full names
        var settings = new ILRepackSettings()
            .SetAssemblies([mainAssembly.ToString(), ..assembliesToMerge.Select(a => a.ToString())])
            .SetInternalize(false)
            .SetParallel(true)
            .SetOutput(mainAssembly.ToString())
            .SetLib(outputDirectory.ToString());  // Tell ILRepack where to find referenced assemblies

        Log.Information("Repacking {Count} assemblies into {MainAssembly}", assembliesToMerge.Length, mainAssembly);
        foreach (var assembly in assembliesToMerge)
            Log.Information("  - {Assembly}", assembly.Name);

        ILRepackTasks.ILRepack(settings);

        foreach (var assembly in assembliesToMerge)
            assembly.DeleteFile();
    }

    // The parameter, or a vatSys that the build downloaded before or downloads now. So you do not need vatSys to
    // build the extension (for example, in GitHub Actions).
    async Task<AbsolutePath> GetVatSysExePath() =>
        VatSysExePath ?? await VatSysBuildTasks.FindOrDownloadVatSys(TemporaryDirectory / "vatsys-setup");

    // The version of a release build (e.g., "1.2.3"), or null for all other builds. A build without a version does not
    // set the version of the assembly.
    string GetVersion()
    {
        if (!string.IsNullOrEmpty(ForceVersion))
            return ForceVersion;

        var releaseVersion = VersionFilePath.ReadAllText().Trim();

        // A tag build checks out the release commit without a branch. So also use the release version when the
        // commit has the tag of the release version.
        var isReleaseBuild =
            GetBranchName() is "main" or "master" ||
            GitRepository?.Tags.Contains($"v{releaseVersion}") == true;

        return isReleaseBuild ? releaseVersion : null;
    }

    // Some CI environments give the branch as a full ref (e.g., "refs/heads/main")
    string GetBranchName()
    {
        const string branchRefPrefix = "refs/heads/";
        var branch = GitRepository?.Branch;
        return branch?.StartsWith(branchRefPrefix) == true ? branch[branchRefPrefix.Length..] : branch;
    }
}
