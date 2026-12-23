using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using GestureSign.Foundation.Localization;
var assembly=typeof(SharedLocalization).Assembly;
var files=assembly.GetManifestResourceNames().Where(n=>n.StartsWith("Shared.")).ToArray();
if(files.Length!=90)throw new Exception($"Expected 90 cultures, found {files.Length}");
Dictionary<string,string> Load(string name) { using var s=assembly.GetManifestResourceStream(name)!;return JsonSerializer.Deserialize<Dictionary<string,string>>(s)!; }
var baseline=Load("Shared.en-US.json");int checks=0;
foreach(var file in files){var culture=file[7..^5]; var entries=Load(file);
if(!entries.Keys.Order().SequenceEqual(baseline.Keys.Order()))throw new Exception("Missing keys: "+culture);
foreach(var (key,value) in entries){
 if(string.IsNullOrWhiteSpace(value)||value.Contains('\uFFFD')||value.Contains("ZXQ",StringComparison.OrdinalIgnoreCase))throw new Exception("Invalid text: "+culture+" "+key);
 string[] Items(string text)=>Regex.Matches(text,@"\{\d+[^{}]*\}").Select(m=>m.Value).Order().ToArray();
 if(!Items(key).SequenceEqual(Items(value)))throw new Exception("Placeholder mismatch: "+culture+" "+key);
 var argsForFormat=Enumerable.Repeat<object>(427,12).ToArray();
 string.Format(CultureInfo.GetCultureInfo(culture),value,argsForFormat);
 if(SharedLocalization.Format(culture,key)!=value)throw new Exception("Catalog lookup failed: "+culture);
 checks++;
}
}
if(SharedLocalization.Format("ja-JP","On")!="オン")throw new Exception("Japanese on label");
// Regression checks for ambiguous English words mistranslated without UI context.
var terminology = new (string Culture, string Key, string Expected)[] {
 ("de-DE", "Right", "Rechte Maustaste"),
 ("ar-SA", "Left", "الزر الأيسر"),
 ("sr-Cyrl-RS", "On", "Укључено"),
 ("ja-JP", "{0}-finger swipe down", "{0}本指で下にスワイプ")
};
foreach(var (culture,key,expected) in terminology)
 if(SharedLocalization.Format(culture,key)!=expected)throw new Exception("Terminology regression: "+culture+" "+key);
foreach(var file in files) {
 var entries=Load(file);
 if(entries["On"]==entries["Off"] || entries["Left"]==entries["Right"])
  throw new Exception("Opposite controls have identical labels: "+file);
 if(entries.Values.Any(v=>v.Contains("हें नांव\n") || v.Contains("हें नांव\r")))
  throw new Exception("Translation service heading leaked into UI: "+file);
}
Console.WriteLine($"PASS: {files.Length} cultures, {checks} catalog entries.");

if(args.Length>0){
var ui=Path.Combine(args[0],"GestureSign.WinUI");
const string literal="\"(?:\\\\.|[^\"\\\\])*\"";
var patterns=new[]{@"SharedFormat\(\s*(?<key>"+literal+@")\s*[,)]",@"SharedText\(\s*"+literal+@"\s*,\s*(?<key>"+literal+@")\s*\)"};
foreach(var path in Directory.GetFiles(ui,"*.cs"))foreach(var pattern in patterns)foreach(Match m in Regex.Matches(Regex.Replace(File.ReadAllText(path), @"(?m)^\s*//[^\r\n]*", ""),pattern)){
var key=JsonSerializer.Deserialize<string>(m.Groups["key"].Value)!;
if(!baseline.ContainsKey(key))throw new Exception("Source text missing from catalog: "+key);
}
Console.WriteLine("PASS: UI source text keys are present in all catalogs.");
}
