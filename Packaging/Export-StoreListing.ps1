param([string]$OutputDirectory = (Join-Path $PSScriptRoot '..\bin\Store\Submission\Listing'))

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$repo = Split-Path -Parent $PSScriptRoot
[IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null

# Render the two real window captures at native resolution in a single desktop screenshot.
$desktop = [Windows.Markup.XamlReader]::Parse(@'
<Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
      Width="1536" Height="864" UseLayoutRounding="True">
  <Grid.Background>
    <LinearGradientBrush StartPoint="0,1" EndPoint="1,0">
      <GradientStop Color="#B6CAF0" Offset="0" />
      <GradientStop Color="#D6CCEF" Offset="0.5" />
      <GradientStop Color="#F4D6F6" Offset="1" />
    </LinearGradientBrush>
  </Grid.Background>
  <StackPanel Name="Windows" Orientation="Horizontal"
              HorizontalAlignment="Center" VerticalAlignment="Center" />
</Grid>
'@)
$windows = $desktop.FindName('Windows')
foreach ($name in @('uploading-files', 'ready-to-share')) {
    $source = [Windows.Media.Imaging.BitmapFrame]::Create([uri](Join-Path $repo "docs\images\$name.png"))
    $window = [Windows.Controls.Image]::new()
    $window.Source = $source
    $window.Width = $source.PixelWidth
    $window.Height = $source.PixelHeight
    $window.Margin = [Windows.Thickness]::new(32, 0, 32, 0)
    $window.Effect = [Windows.Media.Effects.DropShadowEffect]@{
        BlurRadius = 36; Direction = 270; ShadowDepth = 12; Opacity = 0.24
    }
    $windows.Children.Add($window) | Out-Null
}

$size = [Windows.Size]::new($desktop.Width, $desktop.Height)
$windows.Measure([Windows.Size]::new([double]::PositiveInfinity, [double]::PositiveInfinity))
if ($windows.DesiredSize.Width -gt $size.Width -or $windows.DesiredSize.Height -gt $size.Height) {
    throw 'The window captures no longer fit the desktop screenshot. Review the listing layout.'
}
$desktop.Measure($size)
$desktop.Arrange([Windows.Rect]::new($size))
$desktop.UpdateLayout()
$screen = [Windows.Media.Imaging.RenderTargetBitmap]::new($size.Width, $size.Height, 96, 96, [Windows.Media.PixelFormats]::Pbgra32)
$screen.Render($desktop)
$encoder = [Windows.Media.Imaging.PngBitmapEncoder]::new()
$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($screen))
$file = [IO.File]::Create((Join-Path $OutputDirectory 'Desktop.png'))
try { $encoder.Save($file) } finally { $file.Dispose() }

$tile = Join-Path $repo 'Assets\Square150x150Logo.scale-200.png'
$icon = [Windows.Media.Imaging.BitmapFrame]::Create([uri]$tile)
if ($icon.PixelWidth -ne 300 -or $icon.PixelHeight -ne 300) {
    throw 'The Store app tile must be 300 x 300 pixels.'
}
Copy-Item -LiteralPath $tile -Destination (Join-Path $OutputDirectory 'AppTile.png')
Copy-Item -LiteralPath (Join-Path $repo 'docs\store\LISTING.md') -Destination $OutputDirectory
Write-Output "Store listing files: $OutputDirectory"
