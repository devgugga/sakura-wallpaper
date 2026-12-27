# Offline places

Studio embeds `Cities.gz` (226,265 populated places in this snapshot). The desktop renderer has no dependency on this catalog. The Windows label is a proximity estimate. A nearby town may be across an administrative boundary.

## Sources

- [GeoNames cities500](https://download.geonames.org/export/dump/cities500.zip) and [administrative areas](https://download.geonames.org/export/dump/admin1CodesASCII.txt) under [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/). The generator selects populated places, orders them by population, rounds center coordinates to hundredths of a degree and adds state abbreviations for Brazil.
- [Unicode CLDR windowsZones.xml](https://github.com/unicode-org/cldr/blob/main/common/supplemental/windowsZones.xml) maps IANA zone names to Windows identifiers. See [Notices.txt](Notices.txt) for credits and the Unicode license. The build appends these notices to the distributed LICENSE.

## Refresh

Place the three files above in `artifacts/places`. Run `python tools/Build-Cities.py artifacts/places` from the repository root using Python 3.12 and its standard library. Inspect any unmapped zones and run `.\Build.ps1 -WindowTest` before committing the resource. Normal builds use the checked-in catalog and need neither Python nor a network connection.

Upstream extracts change over time. The inputs for v0.8.0 have these SHA-256 values.

```text
91954fd823dcda6a595ce063abe35f235b759e8c542866ec1841650372584f55  cities500.zip
f8f097f17c62ce2d751a235be3cae5ca5d099c5794d8eab3afb0385f08f05813  admin1CodesASCII.txt
5f902f94106a396cb7774f0b0e1ca4dfecb686494045350c0b4935d378e3913b  windowsZones.xml
```
