<#
.SYNOPSIS
  Draws a block-out template for every building in Assets/_Project/Art/Buildings/buildings.json.

.DESCRIPTION
  Templates land in tools/templates/<name>.png. Each is painted over by the image model (see SOURCES.md),
  so generated buildings match the game's parallel projection and grid exactly.

.EXAMPLE
  ./tools/make-building-templates.ps1                 # all buildings
  ./tools/make-building-templates.ps1 -Only bakery    # one building
#>
param(
    [string]$Manifest = "$PSScriptRoot/../Assets/_Project/Art/Buildings/buildings.json",
    [string]$OutDir = "$PSScriptRoot/templates",
    [string]$Only = ""
)

$m = Get-Content $Manifest -Raw | ConvertFrom-Json
foreach ($b in $m.buildings) {
    $name = Split-Path -Leaf $b.art
    if ($Only -and $name -ne $Only) { continue }
    $args = @{
        Name = $name; WidthTiles = $b.widthTiles; Storeys = $b.storeys
        RoofDepthTiles = $m.roofDepthTiles; PixelsPerTile = $m.templatePixelsPerTile
        Out = Join-Path $OutDir "$name.png"
    }
    if ($b.shopGroundFloor) { $args.ShopGroundFloor = $true }
    if ($null -ne $b.door) {
        $args.DoorTiles = $b.door
        if ($null -ne $b.doorWidthTiles) { $args.DoorWidthTiles = $b.doorWidthTiles }
    } else {
        $args.DoorWidthTiles = 0
    }
    & "$PSScriptRoot/building-template.ps1" @args
}
