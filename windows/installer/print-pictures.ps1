# Prints small pictures as Base64, so that they can be looked at from the build log.
param([string]$Folder)
Add-Type -AssemblyName System.Drawing
foreach ($f in Get-ChildItem $Folder -Filter *.jpg -ErrorAction SilentlyContinue) {
    $i = [System.Drawing.Image]::FromFile($f.FullName); $k = [Math]::Min(1, 1000 / $i.Width)
    $small = [System.Drawing.Bitmap]::new([int]($i.Width * $k), [int]($i.Height * $k)); $g = [System.Drawing.Graphics]::FromImage($small)
    $g.InterpolationMode = 'HighQualityBicubic'; $g.DrawImage($i, 0, 0, $small.Width, $small.Height)
    $m = [IO.MemoryStream]::new(); $small.Save($m, [System.Drawing.Imaging.ImageFormat]::Jpeg); $i.Dispose(); $g.Dispose(); $small.Dispose()
    "::group::picture $($f.BaseName)"; $t = [Convert]::ToBase64String($m.ToArray())
    for ($n = 0; $n -lt $t.Length; $n += 8000) { "@@$($f.BaseName)@@" + $t.Substring($n, [Math]::Min(8000, $t.Length - $n)) }
    '::endgroup::'
}
