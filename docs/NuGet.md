# Installing and publishing AtxSharp.Core

## Install from NuGet.org (after publication)

In Visual Studio Community, open Manage NuGet Packages, choose nuget.org, enable Include prerelease, and search for AtxSharp.Core.

Package Manager Console:

    Install-Package AtxSharp.Core -Version 2.0.0-preview.1

.NET CLI:

    dotnet add package AtxSharp.Core --version 2.0.0-preview.1

Requires a project targeting .NET 8 or newer. Android SDK Platform Tools remain an external prerequisite.

## Install a local package before public publication

Download the AtxSharp-NuGet artifact from a successful NuGet Package workflow run, extract it to a folder, then add that folder as a package source under Tools > Options > NuGet Package Manager > Package Sources. Select the local source, enable Include prerelease and install the package.

## First publication to NuGet.org

1. Sign in at https://www.nuget.org/ with the account that will own the package. Confirm the package ID is available or owned by that account.
2. Open the account's Trusted Publishing page. Add a GitHub Actions policy for repository owner lowji194, repository AtxSharp, workflow file nuget.yml, no environment. Allow publishing a new package and subsequent versions for the exact package ID AtxSharp.Core.
3. In this GitHub repository, open Settings > Secrets and variables > Actions > Variables. Create repository variable NUGET_USER containing the NuGet.org profile username (not email).
4. Open Actions > NuGet Package > Run workflow. Select main and enable publish. The workflow builds, runs smoke checks, packs, uploads an artifact, and publishes via short-lived OIDC credentials.
5. Check the workflow result and confirm that the package is indexed on nuget.org.

Never commit API keys. Package versions are immutable; increment Version in AtxSharp.Core.csproj before publishing a new release.

Official documentation: https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing
