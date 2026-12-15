$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
Add-Type -AssemblyName System.Drawing
$sheet=[Drawing.Bitmap]::FromFile((Resolve-Path 'whale.png'))
$iconFile=[IO.BinaryWriter]::new([IO.File]::Create((Join-Path $PSScriptRoot 'whale.ico')))
$icons=@()
try {
  $sizes=@(16,32,48,64,128,256)
  $offset=6+16*$sizes.Count
  $iconFile.Write([uint16]0)
  $iconFile.Write([uint16]1)
  $iconFile.Write([uint16]$sizes.Count)
  foreach($size in $sizes){
    $bitmap=[Drawing.Bitmap]::new($size,$size)
    $g=[Drawing.Graphics]::FromImage($bitmap)
    $g.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.DrawImage($sheet,[Drawing.Rectangle]::new(0,0,$size,$size),0,0,($sheet.Width/2),($sheet.Height/2),[Drawing.GraphicsUnit]::Pixel)
    $stream=[IO.MemoryStream]::new()
    $bitmap.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
    $icons+=,$stream.ToArray()
    $iconFile.Write([byte]($size%256))
    $iconFile.Write([byte]($size%256))
    $iconFile.Write([uint16]0)
    $iconFile.Write([uint16]1)
    $iconFile.Write([uint16]32)
    $iconFile.Write([int]$stream.Length)
    $iconFile.Write([int]$offset)
    $offset+=$stream.Length
    $stream.Dispose()
    $g.Dispose()
    $bitmap.Dispose()
  }
  foreach($bytes in $icons){$iconFile.Write([byte[]]$bytes)}
}finally{$iconFile.Dispose();$sheet.Dispose()}
$outfitResources=@(Get-ChildItem -LiteralPath outfits -Filter '*.png' -File | Sort-Object Name | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" })
& "$fx\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 /out:FatFishPet.exe /win32icon:whale.ico /lib:"$fx\WPF" /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll,System.Net.Http.dll /resource:whale.png,whale.png /resource:moves.png,moves.png /resource:claude.png,claude.png @outfitResources Pet.cs Play.cs Motion.cs Voice.cs VoiceRecognizer.cs VoiceCommands.cs VoiceReply.cs Handoff.cs Menu.cs Wardrobe.cs OutfitEffect.cs OutfitMotion.cs Life.cs Walk.cs IdleMoves.cs Singing.cs Microphones.cs
exit $LASTEXITCODE

