using System;
using System.Diagnostics;
using System.Collections.Generic;
class MemoryLookupTest {
 static void Main(string[] args){
  var timer=Stopwatch.StartNew();
  var bytes=EnglishDictionary.WarmMemory(args[0]);
  Console.WriteLine("snapshot bytes="+bytes+" ms="+timer.Elapsed.TotalMilliseconds);
  var samples=new[]{"aluminium","open","keyring","There","single","etched","number","should","ferments","went","knives","zzzznonexistent"};
  foreach(var word in samples){
   timer.Restart();var result=EnglishDictionary.Lookup(args[0],word,out var display);
   Console.WriteLine(word+" ms="+timer.Elapsed.TotalMilliseconds.ToString("F3"));
   if(string.IsNullOrEmpty(display))throw new Exception("missing display");
   if(word=="ferments"&&!result.Contains("LEMMA: ferment"))throw new Exception("lemma");
   if(word=="went"&&!result.Contains("LEMMA: go"))throw new Exception("lemma");
   if(word=="knives"&&!result.Contains("LEMMA: knife"))throw new Exception("lemma");
   if(word=="zzzznonexistent"&&!result.StartsWith("No ECDICT entry"))throw new Exception("miss");
  }
 }
}
