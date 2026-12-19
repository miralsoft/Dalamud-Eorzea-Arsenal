<#
.SYNOPSIS
    Puts images/icon.png into the packaged plugin archive.

.DESCRIPTION
    DalamudPackager enumerates the output folder without descending into it, so a subfolder never
    reaches the archive: it copies the icon next to latest.zip and leaves it out of it. The developer
    build then has an icon and every installed copy shows Dalamud's default instead.

    Written with the archive API rather than Compress-Archive because the entry name matters. Windows
    PowerShell writes 'images\icon.png' with a backslash, which is not a zip path separator, and an
    extractor is then free to produce one file with a backslash in its name rather than a folder.

.PARAMETER Archive
    The packaged latest.zip.

.PARAMETER Icon
    The icon file to add.

.PARAMETER Folder
    Optional: a folder of the build output whose files go into the archive under the same relative
    path, for example 'licences', where ArsenalUI's licence texts are copied (LGPL-3.0 and the fonts'
    OFL). They are owed to every installed copy, and the packager would drop them like the icon.

.PARAMETER Root
    The build output folder that Folder is relative to.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string] $Archive,
    [Parameter(Mandatory = $true)][string] $Icon,
    [string] $Folder = '',
    [string] $Root = ''
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $Archive)) { throw "No archive at '$Archive'." }
if (-not (Test-Path -LiteralPath $Icon)) { throw "No icon at '$Icon'." }

Add-Type -AssemblyName System.IO.Compression.FileSystem

# Entry name and source path of every file to add; entry names always with forward slashes.
$files = @(@{ Name = 'images/icon.png'; Path = (Resolve-Path -LiteralPath $Icon).Path })
if ($Folder -ne '') {
    $base = (Resolve-Path -LiteralPath $Root).Path.TrimEnd('\', '/')
    $source = Join-Path $base $Folder
    if (-not (Test-Path -LiteralPath $source)) { throw "No folder at '$source'." }
    foreach ($file in Get-ChildItem -LiteralPath $source -File -Recurse) {
        $relative = $file.FullName.Substring($base.Length + 1).Replace('\', '/')
        $files += @{ Name = $relative; Path = $file.FullName }
    }
}

$zip = [System.IO.Compression.ZipFile]::Open((Resolve-Path -LiteralPath $Archive).Path, 'Update')
try {
    foreach ($file in $files) {
        # A rebuild recreates the archive, but never assume it: two entries of the same name is a valid
        # zip and an unpredictable extraction. The packager does pick up some subfolders (licences/),
        # but writes them with backslashes, which are not zip separators: those copies go too.
        $existing = $zip.Entries | Where-Object { $_.FullName.Replace('\', '/') -eq $file.Name }
        foreach ($entry in @($existing)) { $entry.Delete() }

        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
            $zip, $file.Path, $file.Name) | Out-Null
    }
}
finally {
    $zip.Dispose()
}

Write-Output "added $($files.Count) file(s) to $Archive"
