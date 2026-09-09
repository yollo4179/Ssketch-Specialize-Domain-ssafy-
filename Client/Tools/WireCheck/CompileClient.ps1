$ErrorActionPreference = 'Stop'
$clientRoot = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
[xml]$project = [IO.File]::ReadAllText((Join-Path $clientRoot 'Assembly-CSharp.csproj'))
$tempRoot = Join-Path $clientRoot 'Temp/DrawingCompile'
New-Item -ItemType Directory -Force -Path $tempRoot | Out-Null
$arguments = New-Object 'System.Collections.Generic.List[string]'
foreach ($option in @('/nostdlib+', '/target:library', '/langversion:9.0', '/unsafe+', '/warn:0')) { $arguments.Add($option) }
$arguments.Add('/out:"' + (Join-Path $tempRoot 'Assembly-CSharp.dll') + '"')
$defines = $project.Project.PropertyGroup.DefineConstants | Where-Object { $_ } | Select-Object -First 1
$arguments.Add('/define:' + $defines)
foreach ($reference in $project.Project.ItemGroup.Reference) {
    if (-not $reference.HintPath) { continue }
    $referencePath = $reference.HintPath
    if (-not [IO.Path]::IsPathRooted($referencePath)) { $referencePath = Join-Path $clientRoot $referencePath }
    $arguments.Add('/reference:"' + $referencePath + '"')
}
foreach ($name in @('ChatChannelSample.dll', 'ChatChannelSample.Editor.dll')) {
    $arguments.Add('/reference:"' + (Join-Path $clientRoot ('Library/ScriptAssemblies/' + $name)) + '"')
}
$sources = New-Object 'System.Collections.Generic.HashSet[string]' ([StringComparer]::OrdinalIgnoreCase)
foreach ($source in $project.Project.ItemGroup.Compile) {
    if ($source.Include) { [void]$sources.Add([IO.Path]::GetFullPath((Join-Path $clientRoot $source.Include))) }
}
# Include new runtime files before Unity regenerates the IDE project.
foreach ($source in (& rg --files (Join-Path $clientRoot 'Assets/Game') -g '*.cs' -g '!**/Editor/**' -g '!**/Tests/**')) {
    [void]$sources.Add([IO.Path]::GetFullPath($source))
}
foreach ($source in $sources) { $arguments.Add('"' + $source + '"') }
$responseFile = Join-Path $tempRoot 'compile.rsp'
[IO.File]::WriteAllLines($responseFile, $arguments)
$sdk = (& dotnet --list-sdks | Select-Object -Last 1)
if ($sdk -notmatch '^([^ ]+) \[(.+)\]$') { throw 'Could not locate installed .NET SDK.' }
$compiler = Join-Path (Join-Path $Matches[2] $Matches[1]) 'Roslyn/bincore/csc.dll'
& dotnet $compiler ('@' + $responseFile)
if ($LASTEXITCODE -ne 0) { throw 'Client C# compilation failed.' }
Write-Output ('Client C# compilation passed (' + $sources.Count + ' sources; existing Unity references).')
