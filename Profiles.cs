using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace WaveStudio
{
    // Names and levels only. No Bluetooth addresses, serial numbers or system volume.
    internal sealed class Profiles
    {
        internal readonly List<EqCurve> Items = new List<EqCurve>();
        readonly string file;
        internal Profiles(string path) { file = path; }
        internal static bool ValidName(string name)
        {
            return !String.IsNullOrWhiteSpace(name) && name.Trim().Length<=28 &&
                   name.All(c=>!Char.IsControl(c)) && !name.Any(c=>c=='\u202e'||c=='\u202d');
        }
        internal static string DefaultPath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WaveStudio","profiles.txt");

        internal void Load()
        {
            Items.Clear();
            if(!File.Exists(file))return;
            if(new FileInfo(file).Length>65536)throw new InvalidDataException();
            foreach(string line in File.ReadAllLines(file,Encoding.UTF8))
            {
                if(Items.Count>=40)break;
                var cells=line.Split('\t');
                if(cells.Length!=11||!ValidName(cells[0]))continue;
                string label=cells[0].Trim();
                if(Items.Any(c=>c.Title.Equals(label,StringComparison.OrdinalIgnoreCase)))continue;
                var gains=new float[10];
                bool parsed=true;
                for(int i=0;i<10;i++)
                    if(!float.TryParse(cells[i+1],NumberStyles.Float,CultureInfo.InvariantCulture,out gains[i]))
                    {parsed=false;break;}
                if(parsed&&EqCurve.Valid(gains))Items.Add(EqCurve.Custom(gains,label));
            }
        }
        internal void Save(string name, float[] gains)
        {
            if(!ValidName(name)||!EqCurve.Valid(gains))throw new ArgumentException();
            name=name.Trim();
            var updated=Items.ToList();
            int index=updated.FindIndex(p=>String.Equals(p.Title,name,StringComparison.OrdinalIgnoreCase));
            var c=EqCurve.Custom(gains,name);
            if(index>=0)updated[index]=c;
            else if(updated.Count>=40)throw new InvalidOperationException("Сохранено 40 профилей. Удалите один из них.");
            else updated.Add(c);
            Write(updated);
        }
        internal void Remove(EqCurve item)
        {
            var next=Items.ToList();next.Remove(item);Write(next);
        }
        void Write(List<EqCurve> updated)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            var tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                File.WriteAllLines(tmp,updated.Select(c=>c.Title+"\t"+String.Join("\t",c.Gains.Select(g=>g.ToString("R",CultureInfo.InvariantCulture)))),new UTF8Encoding(false));
                if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
                Items.Clear();Items.AddRange(updated);
            }
            finally { if(File.Exists(tmp)) File.Delete(tmp); }
        }
    }
}

