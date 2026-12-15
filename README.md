<h1 align="center">
  vatSys Plugin Template
</h1>

<h3 align="center">
  A batteries-included template for building vatSys plugins.

  [![GitHub Workflow Status](https://img.shields.io/github/actions/workflow/status/YuKitsune/vatSysPluginTemplate/build.yml?branch=main)](https://github.com/YuKitsune/vatSysPluginTemplate/actions/workflows/build.yml)
  [![License](https://img.shields.io/github/license/YuKitsune/vatSysPluginTemplate)](https://github.com/YuKitsune/vatSysPluginTemplate/blob/main/LICENSE)
  [![Latest Release](https://img.shields.io/github/v/release/YuKitsune/vatSysPluginTemplate?include_prereleases)](https://github.com/YuKitsune/vatSysPluginTemplate/releases)
  [![built with Fallout](https://img.shields.io/badge/built%20with-Fallout-F5C800?logo=data%3Aimage%2Fsvg%2Bxml%3Bbase64%2CPHN2ZyB4bWxucz0iaHR0cDovL3d3dy53My5vcmcvMjAwMC9zdmciIHZpZXdCb3g9IjAgMCAyNCAyNCI%2BPGNpcmNsZSBjeD0iMTIiIGN5PSIxMiIgcj0iMTIiIGZpbGw9IiNGNUM4MDAiLz48ZyBmaWxsPSIjMTExIj48Y2lyY2xlIGN4PSIxMiIgY3k9IjEyIiByPSIzLjEiLz48cGF0aCBkPSJNOS45OSA5LjAyQTMuNiAzLjYgMCAwIDEgMTQuMDEgOS4wMkwxOC40OSAyLjM4QTExLjYgMTEuNiAwIDAgMCA1LjUxIDIuMzhaTTE1LjU5IDExLjc1QTMuNiAzLjYgMCAwIDEgMTMuNTggMTUuMjRMMTcuMDkgMjIuNDNBMTEuNiAxMS42IDAgMCAwIDIzLjU3IDExLjE5Wk0xMC40MiAxNS4yNEEzLjYgMy42IDAgMCAxIDguNDEgMTEuNzVMMC40MyAxMS4xOUExMS42IDExLjYgMCAwIDAgNi45MSAyMi40M1oiLz48L2c%2BPC9zdmc%2B)](https://github.com/Fallout-build/Fallout)
</h3>

## What's Included

- **[vatSys Extensions](https://github.com/YuKitsune/vatSysToolbox):** The common code that vatSys extensions need. The extension uses it to show errors, show WPF views in vatSys windows, do background work, and send messages to other plugins. The packages are configured and ready to use.
- **[MediatR](https://github.com/LuckyPennySoftware/MediatR):** Sends requests from the plugin to the handlers in `MyPlugin.Core`. Thus, the logic of the plugin stays separate from vatSys. It also handles the messages from other plugins.
- **[MVVM Community Toolkit](https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/):** Makes the view models of the WPF windows. It generates the properties and the commands that the views bind to.
- **[Polyfill](https://github.com/SimonCropp/Polyfill):** Adds the newer C# features and .NET APIs to .NET Framework 4.7.2, which vatSys uses. Thus, you can use records and `init` properties in the plugin.
- **[xUnit](https://xunit.net/), [Shouldly](https://docs.shouldly.org/), and [NSubstitute](https://nsubstitute.github.io/):** Test `MyPlugin.Core`. The tests do not need vatSys, thus they run on Windows, macOS, and Linux.
- **[Fallout](https://github.com/Fallout-build/Fallout):** Builds the plugin. It compiles, tests, installs, packages, and releases the plugin, with the same commands on your computer and in GitHub Actions. It also downloads vatSys, so you do not need vatSys installed to build the plugin. The `VatSysExtensions.Fallout` package gives the vatSys build tasks.
- **[ILRepack](https://github.com/gluck/il-repack):** Merges the dependencies into the plugin assembly. This prevents conflicts with other plugins that use different versions of the same assemblies. See [ILRepack](#ilrepack).
- **[release-please](https://github.com/googleapis/release-please):** Makes the releases from the commit messages. It updates the changelog and the version, and creates the GitHub release. See [Distribution](#distribution).
- **GitHub workflows:** Build and test each push and pull request, and upload the extension and the plugin to each release.

## Getting Started

### Prerequisites

You can build and test most of your plugin on Windows, macOS, or Linux. But vatSys runs only on Windows. Thus, to build the plugin, install it, and try it in vatSys, you must use Windows.

On all computers, you need the .NET SDK, version 10.0.401 or later. This is the version that `global.json` specifies. Get it from the [.NET download page](https://dotnet.microsoft.com/download).

On the Windows computer where you run the plugin, you also need:

- [vatSys](https://virtualairtrafficsystem.com/), with a profile to install the plugin into.
- .NET Framework 4.7.2 or later. Most Windows computers already have it.

You do not need vatSys to build the plugin. It will be downloaded automatically as part of the build process.

### Installing Fallout

The build uses [Fallout](https://github.com/Fallout-build/Fallout). To install it, run this command in the root of the repository:

```shell
dotnet tool restore
```

Then run the build targets with `dotnet fallout <target>`. For example:

```shell
dotnet fallout Compile
```

If you do not want to install the tool, use the build scripts in place of `dotnet fallout`: `./build.sh` on macOS and Linux, or `.\build.cmd` on Windows.

### Configuring GitHub

release-please opens the release pull request with the `GITHUB_TOKEN` of the workflow. GitHub does not let `GITHUB_TOKEN` open pull requests unless you allow it. In **Settings** > **Actions** > **General**, select **Allow GitHub Actions to create and approve pull requests**.

### Bootstrapping the plugin

The template uses these names:

- `My Plugin`: The display name of the plugin shown in vatSys.
- `MyPlugin`: The name of the projects, the solution, the assemblies, the root namespaces, and the plugin directory. It must be a valid C# namespace.
- `dev.example.my-plugin`: The mailbox name, and the ID of the extension in `extension.json`. Other plugins use this name to send messages to your plugin. Use a lowercase reverse DNS name.

To replace them with the names of your plugin:

1. Select **Use this template** on GitHub to make your repository, then clone it.
2. Run the `Bootstrap` target:

    ```shell
    dotnet fallout Bootstrap --plugin-name "Hold Plugin" --project-name HoldPlugin --mailbox-name dev.example.hold
    ```

3. Commit the changes.

The `Bootstrap` target will configure the project with the values you provide.

The target runs only when the `.template` file exists. Thus, you can run it only one time.

### Installing the plugin

To compile the plugin and install it in a vatSys profile, run this command on Windows:

```shell
dotnet fallout Install --profile-name "<profile name>"
```

The `Debug` configuration installs the plugin to `Documents\vatSys Files\Profiles\<profile name>\Plugins\MyPlugin - Debug`. Without `--profile-name`, the build installs the plugin for all the profiles, to `<vatSys directory>\bin\Plugins`. The vatSys directory is usually in Program Files, thus run the build as an administrator.

The `Install` target installs the extension. The [vatSys Extension Host](https://github.com/YuKitsune/vatSysToolbox/tree/main/source/VatSysExtensionHost) must be installed to load it. To install the plugin build in its place, add `--install-as-plugin`. Do not install both, because vatSys would run the plugin two times.

The build compiles the plugin with a copy of vatSys that it downloads to `.fallout/temp`. To compile with a different vatSys, set `--vat-sys-exe-path` to the path of `vatSys.exe`.

To remove the plugin:

```shell
dotnet fallout Uninstall --profile-name "<profile name>"
```

### Testing the plugin

To run the tests:

```shell
dotnet fallout Test
```

The tests do not use vatSys. You can run them on Windows, macOS, and Linux.

The `build` workflow runs the tests for each push and pull request to `main`. The `Package` target also runs them, thus a release cannot contain a plugin that fails its tests.

## Project Structure

- `MyPlugin`: The vatSys extension, and the plugin build of it. It connects vatSys to the logic in `MyPlugin.Core`. It also contains the windows and the menu items. This is the only project that references vatSys.
- `MyPlugin.Core`: The logic of the plugin. It does not reference vatSys. It targets .NET Framework 4.7.2 for the plugin, and .NET 10 for the tests. Thus, you can develop it on Windows, macOS, and Linux.
- `MyPlugin.Tests`: The xUnit tests of `MyPlugin.Core`. It targets .NET 10, and it does not reference `MyPlugin`.
- `build`: The Fallout build. It compiles, tests, installs, packages, and releases the plugin.

```mermaid
flowchart LR
    vatSys["vatSys"]
    Plugin["MyPlugin"]
    Core["MyPlugin.Core"]
    Tests["MyPlugin.Tests"]

    Plugin --> vatSys
    Plugin --> Core
    Tests --> Core
```

### The example counter

The template contains a small example, so you can see how the projects work together. Replace it with the functionality of your plugin.

1. In vatSys, select `My Plugin` in the `Tools` menu. The plugin opens the counter window.
2. The window shows the value of the counter. When you click `INCREMENT`, the `CounterViewModel` sends an `IncrementCounterRequest` with MediatR.
3. The `IncrementCounterHandler` in `MyPlugin.Core` adds one to the `Counter`, and returns the new value.
4. The view model sets its `Count` property to the new value, and the window shows it.

```mermaid
flowchart LR
    subgraph Plugin["MyPlugin"]
        View["CounterView"]
        ViewModel["CounterViewModel"]
    end
    subgraph Core["MyPlugin.Core"]
        Handler["IncrementCounterHandler"]
        Counter["Counter"]
    end

    View -- binds to --> ViewModel
    ViewModel -- IncrementCounterRequest --> Handler
    Handler --> Counter
```

The view model uses the [MVVM Community Toolkit](https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/). `[ObservableProperty]` makes the `Count` property, and `[RelayCommand]` makes the `IncrementCommand` that the button binds to. `MyPlugin.Tests` tests the handlers and the counter.

## Extension and plugin

`MyPlugin` builds in two ways:

- **Extension** (the default build): `Extension` implements `IExtension`, and `extension.json` describes it. The [vatSys Extension Host](https://github.com/YuKitsune/vatSysToolbox/tree/main/source/VatSysExtensionHost) loads it, and can start, stop, and reload it while vatSys runs. Thus, you can try a new build without a restart of vatSys.
- **Plugin** (`-p:BuildAsPlugin=true`): the `PLUGIN` symbol adds the `Plugin` class. It inherits from `ExtensionToPluginAdapter`, which runs the extension as a normal vatSys plugin. vatSys loads it when it starts, without the extension host.

`StopAsync` must undo all that `StartAsync` did: remove the menu items, close the windows, and unsubscribe from the events. `Extension` keeps an undo action for each step of the start. See [VatSysExtensions.Hosting](https://github.com/YuKitsune/vatSysToolbox/blob/main/source/VatSysExtensions.Hosting/README.md) for the details.

The `Compile` target makes both builds. The `Package` target makes a `.vsext` package for the extension and a zip file for the plugin, and the release contains both.

## Distribution

The plugin uses [release-please](https://github.com/googleapis/release-please) and [Conventional Commits](https://www.conventionalcommits.org/) to make releases:

1. When you push commits to `main`, the `build` workflow compiles the plugin and runs the tests.
2. The `release-please` workflow opens or updates the release pull request. The pull request updates `CHANGELOG.md` and `version.txt` from the commit messages.
3. When you merge the release pull request, release-please creates the `v<version>` tag and the GitHub release. The release notes are the new entry in `CHANGELOG.md`.
4. The `release-please` workflow then starts the `release` workflow on the tag. The `Release` target builds the extension and the plugin, and uploads both to the release.

The release contains two files:

- `dev.example.my-plugin-<version>.vsext`: The extension. The extension host extracts it, thus the users do not need to unblock its files.
- `MyPlugin.<version>.zip`: The plugin. It contains the plugin assembly, `unblock-dlls.bat`, `CHANGELOG.md`, and `version.txt`.

On `main` and on release tags, the build uses the version in `version.txt`. On other branches, the build does not set a version. Thus, the assembly has the version in the project file (`0.0.0`), and the names of the packages have the short commit hash (for example, `MyPlugin.1a2b3c4.zip`). To build a different version, set `--force-version`.

The `build` workflow does not run for the release pull request, because GitHub does not run workflows for pull requests that `GITHUB_TOKEN` opens. It runs when you merge the pull request into `main`.

### ILRepack

vatSys loads all the plugins into the same process. If two plugins use different versions of the same assembly (for example, VatSysExtensions.Core or MediatR), vatSys can load only one of the versions. Then one of the plugins can use the incorrect version, and fail.

To prevent this, the build uses [ILRepack](https://github.com/gluck/il-repack) to merge `MyPlugin.Core` and all the other dependencies into `MyPlugin.dll`. Each plugin then has its own copy of its dependencies, inside its own assembly. The `Install` and `Package` targets merge the assemblies of both builds.

Some assemblies must stay separate. For example, [Harmony](https://github.com/pardeike/Harmony) shares the patches of all the plugins that use it. If you merge it into your plugin, that shared state can break.

To keep an assembly separate, add its file name to `RepackExcludedAssemblyFileNames` in `build/Build.cs`. The template has Harmony in the list as an example, but it is commented out. If your plugin uses Harmony, uncomment it:

```csharp
static readonly string[] RepackExcludedAssemblyFileNames =
[
    // Harmony must stay a separate assembly. Do not merge it into the plugin assembly.
    "0Harmony.dll",
];
```

The build then copies the assembly next to `MyPlugin.dll`, and the zip file contains it.

## Resources

- [vatSys Extensions](https://github.com/YuKitsune/vatSysToolbox)
- [Fallout](https://github.com/Fallout-build/Fallout)
