using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using Sakura.Application;

namespace Sakura.Studio
{
    // The wallpaper never opens the catalog. Studio loads one immutable copy
    // on a worker and shares the same rows between lookup and text search.
    sealed class CityCatalog
    {
        sealed class Area
        {
            public string Title, Zone, Key;
        }

        struct City
        {
            public string Name, Key, Alias;
            public short North, East;
            public Area Area;
        }

        readonly City[] cities;

        static string ReadText(BinaryReader input)
        {
            return Encoding.UTF8.GetString(input.ReadBytes(input.ReadByte()));
        }

        public CityCatalog()
        {
            using (var data = typeof(CityCatalog).Assembly.GetManifestResourceStream("Sakura.Cities.gz"))
            using (var input = new BinaryReader(new GZipStream(data,CompressionMode.Decompress)))
            {
                var areas = new Area[input.ReadUInt16()];
                cities = new City[input.ReadInt32()];
                for (int i=0; i<areas.Length; i++)
                {
                    string title = ReadText(input);
                    areas[i] = new Area { Title=title, Zone=ReadText(input), Key=" "+Normalize(title)+" " };
                }
                for (int i=0; i<cities.Length; i++)
                {
                    var city = new City { North=input.ReadInt16(), East=input.ReadInt16(),
                        Area=areas[input.ReadUInt16()], Name=ReadText(input) };
                    string ascii = ReadText(input);
                    city.Key = Normalize(city.Name);
                    if (ascii.Length>0)
                    {
                        string alias = Normalize(ascii);
                        if (alias!=city.Key) city.Alias=alias;
                    }
                    cities[i]=city;
                }
            }
        }

        static string Normalize(string text)
        {
            string decomposed;
            try { decomposed = text.Normalize(NormalizationForm.FormD); }
            catch (ArgumentException) { return ""; }
            var key = new StringBuilder(decomposed.Length);
            foreach (char c in decomposed)
            {
                if (char.IsLetterOrDigit(c)) key.Append(char.ToLowerInvariant(c));
                else if (CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark &&
                    key.Length>0 && key[key.Length-1]!=' ') key.Append(' ');
            }
            return key.ToString().TrimEnd();
        }

        // Use the unrounded fix transiently to choose the nearest center.
        // Reject distant matches rather than guessing a city across open water.
        public WeatherRegion Nearest(double latitude,double longitude)
        {
            const double rad = Math.PI/180;
            double best = Math.Pow(Math.Sin(60.0/(2*6371)),2);
            int found = -1;
            double cos = Math.Cos(latitude*rad);
            for (int i=0; i<cities.Length; i++)
            {
                double lat = cities[i].North*.01;
                if (Math.Abs(latitude-lat)>.55) continue;
                double dy = Math.Sin((latitude-lat)*rad*.5);
                double dx = Math.Sin((longitude-cities[i].East*.01)*rad*.5);
                double distance = dy*dy + cos*Math.Cos(lat*rad)*dx*dx;
                if (distance<best) { best=distance; found=i; }
            }
            if (found<0) return new WeatherRegion(latitude,longitude);
            City c=cities[found];
            return new WeatherRegion(latitude,longitude,c.Name,c.Area.Title,c.Area.Zone);
        }

        public string Name(int id) { return cities[id].Name; }
        public string Details(int id) { return cities[id].Area.Title; }

        public WeatherRegion Pick(int id)
        {
            var city=cities[id];
            return new WeatherRegion(city.North*.01,city.East*.01,city.Name,city.Area.Title,city.Area.Zone,true);
        }

        // Within each rank retain the population order of the embedded data.
        public int[] Search(string text)
        {
            string[] fields=text.Split(new[]{','},2);
            string query=Normalize(fields[0]);
            string filter=fields.Length>1 ? Normalize(fields[1]) : "";
            if (filter.Length==2) filter=" "+filter+" ";
            if (query.Length==0) return new int[0];
            var exact=new List<int>();
            var prefix=new List<int>();
            var other=new List<int>();
            for (int i=0; i<cities.Length; i++)
            {
                var c=cities[i];
                int at=c.Key.IndexOf(query,StringComparison.Ordinal);
                if (at<0 && c.Alias!=null) at=c.Alias.IndexOf(query,StringComparison.Ordinal);
                if (at<0 || (filter.Length>0 && c.Area.Key.IndexOf(filter,StringComparison.Ordinal)<0)) continue;
                if (query==c.Key || query==c.Alias) exact.Add(i);
                else if (at==0) prefix.Add(i);
                else other.Add(i);
            }
            exact.AddRange(prefix);
            exact.AddRange(other);
            return exact.ToArray();
        }
    }
}
