using System;
class DictionaryTest {
    static void Main(string[] args) {
        Console.OutputEncoding=System.Text.Encoding.UTF8;
        foreach(var word in new[]{"conscience","ferments","went","knives","PRIMORDIAL","zzzznonexistent"}) {
            var result=EnglishDictionary.Lookup(args[0],word);
            Console.WriteLine(result);
            Console.WriteLine();
            if(word=="ferments"&&!result.Contains("LEMMA: ferment"))throw new Exception("lemma mismatch");
            if(word=="went"&&!result.Contains("LEMMA: go"))throw new Exception("lemma mismatch");
            if(word=="knives"&&!result.Contains("LEMMA: knife"))throw new Exception("lemma mismatch");
            if(word=="zzzznonexistent"&&!result.StartsWith("No ECDICT entry"))throw new Exception("miss mismatch");
        }
    }
}
