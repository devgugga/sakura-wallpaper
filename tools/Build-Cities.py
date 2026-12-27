"""Rebuild the Studio-only gazetteer from public data. No network at build time."""
import gzip
import pathlib
import struct
import sys
import zipfile
import xml.etree.ElementTree as ET

source = pathlib.Path(sys.argv[1])
output = pathlib.Path(__file__).resolve().parents[1] / 'data' / 'Cities.gz'
states = 'XX AC AL AP AM BA CE DF ES XX XX MS XX MA MT MG PA PB PR XX PI RJ RN RS RO RR SC SP SE GO PE TO'.split()
names = {}
for line in (source / 'admin1CodesASCII.txt').read_text(encoding='utf-8').splitlines():
    code, name, *_ = line.split('\t')
    names[code] = name
zones = {}
for item in ET.parse(source / 'windowsZones.xml').iter('mapZone'):
    for zone in item.attrib['type'].split():
        zones[zone] = item.attrib['other']
for alias, canonical in [('Asia/Kolkata', 'Asia/Calcutta'), ('Europe/Kyiv', 'Europe/Kiev'),
                         ('America/Nuuk', 'America/Godthab'), ('Asia/Kathmandu', 'Asia/Katmandu'),
                         ('America/Indiana/Indianapolis', 'America/Indianapolis'),
                         ('America/Kentucky/Louisville', 'America/Louisville'),
                         ('America/Atikokan', 'America/Coral_Harbour'), ('Atlantic/Faroe', 'Atlantic/Faeroe'),
                         ('Asia/Ho_Chi_Minh', 'Asia/Saigon'), ('Africa/Asmara', 'Africa/Asmera'),
                         ('Pacific/Pohnpei', 'Pacific/Ponape'), ('Pacific/Chuuk', 'Pacific/Truk'),
                         ('Asia/Yangon', 'Asia/Rangoon'), ('Pacific/Kanton', 'Pacific/Enderbury')]:
    zones.setdefault(alias, zones.get(canonical, ''))

for name in ('Buenos_Aires', 'Cordoba', 'Catamarca', 'Jujuy', 'Mendoza'):
    zones.setdefault('America/Argentina/' + name, zones['America/' + name])

areas = {}
cities = []
with zipfile.ZipFile(source / 'cities500.zip') as archive:
    for line in archive.open('cities500.txt'):
        fields = line.decode('utf-8').split('\t')
        if fields[7] not in ('PPL', 'PPLC', 'PPLA', 'PPLA2', 'PPLA3', 'PPLA4', 'PPLA5', 'STLMT'):
            continue
        name, ascii_name = fields[1:3]
        country, admin = fields[8], fields[10]
        area = names.get(country + '.' + admin, '')
        short = states[int(admin)] if country == 'BR' and admin.isdigit() and int(admin) < len(states) else admin
        if country == 'BR' and short not in ('XX', ''):
            area = short + ' · ' + area
        label = (area + ' · ' if area else '') + country
        region = areas.setdefault((label, zones.get(fields[17], '')), len(areas))
        lat, lon = (round(float(x) * 100) for x in fields[4:6])
        cities.append((int(fields[14]), lat, lon, region, name, ascii_name if ascii_name != name else ''))
cities.sort(key=lambda row: -row[0])


def string(file, text):
    data = text.encode('utf-8')
    if len(data) > 255:
        raise ValueError(text)
    file.write(bytes([len(data)]) + data)


with output.open('wb') as file, gzip.GzipFile(filename='', fileobj=file, mode='wb', mtime=0) as out:
    out.write(struct.pack('<HI', len(areas), len(cities)))
    for label, zone in areas:
        string(out, label)
        string(out, zone)
    for _, lat, lon, region, name, alternate in cities:
        out.write(struct.pack('<hhH', lat, lon, region))
        string(out, name)
        string(out, alternate)
print(len(cities), 'places,', len(areas), 'regions,', output.stat().st_size, 'bytes')
print('No Windows zone:', [area for area, zone in areas if not zone][:20])
