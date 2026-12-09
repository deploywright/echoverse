param(
    [Parameter(Mandatory)] [string] $FrameDirectory,
    [Parameter(Mandatory)] [string] $Output
)

$ErrorActionPreference = 'Stop'
$directory = (Resolve-Path -LiteralPath $FrameDirectory).Path
$destination = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Output)
if (Test-Path -LiteralPath $destination) {
    throw "The output already exists."
}

$frames = @(Import-Csv -LiteralPath (Join-Path $directory 'FrameTimes.csv'))
if ($frames.Count -lt 2) {
    throw "At least two captured frames are required."
}

$culture = [Globalization.CultureInfo]::InvariantCulture
$manifest = [Collections.Generic.List[string]]::new()
$manifest.Add('ffconcat version 1.0')
$previous = [double]::NegativeInfinity
$lastDuration = 0.0
for ($i = 0; $i -lt $frames.Count; $i++) {
    $frame = $frames[$i]
    if ($frame.frame -notmatch '^Frame_\d{4}\.png$') {
        throw "Unexpected frame filename: $($frame.frame)"
    }

    $time = [double]::Parse($frame.elapsed_seconds, $culture)
    if ($time -le $previous -or [double]::IsNaN($time) -or [double]::IsInfinity($time)) {
        throw "Capture timestamps must increase."
    }
    $previous = $time

    $folder = $directory.Replace('\', '/').Replace("'", "'\''")
    if (!(Test-Path -LiteralPath (Join-Path $directory $frame.frame) -PathType Leaf)) {
        throw "Missing captured frame: $($frame.frame)"
    }
    $manifest.Add("file '$folder/$($frame.frame)'")

    if ($i + 1 -lt $frames.Count) {
        $lastDuration = [double]::Parse($frames[$i + 1].elapsed_seconds, $culture) - $time
    }
    $manifest.Add("duration $($lastDuration.ToString('F6', $culture))")
}
$manifest.Add("file '$folder/$($frames[-1].frame)'")

$manifestPath = [IO.Path]::GetTempFileName()
try {
    [IO.File]::WriteAllLines($manifestPath, $manifest)
    & ffmpeg -hide_banner -loglevel error -n -f concat -safe 0 -i $manifestPath -vf fps=30 -c:v libx264 -pix_fmt yuv420p -movflags +faststart $destination
    if ($LASTEXITCODE -ne 0) { throw "ffmpeg failed with exit code $LASTEXITCODE." }
    & ffprobe -v error -select_streams v:0 -show_entries stream=width,height,codec_name,r_frame_rate:format=duration -of json $destination
    if ($LASTEXITCODE -ne 0) { throw "ffprobe failed with exit code $LASTEXITCODE." }
}
finally {
    Remove-Item -LiteralPath $manifestPath
}
