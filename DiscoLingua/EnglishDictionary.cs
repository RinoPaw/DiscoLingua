using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

internal static class EnglishDictionary
{
    private const string Sqlite="winsqlite3.dll";
    private static readonly object Sync=new object();
    private static readonly Dictionary<string,(string Log,string Display)> cache=new Dictionary<string,(string,string)>(StringComparer.OrdinalIgnoreCase);
    private static IntPtr connection;
    private static IntPtr residentBytes;
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)]
    private static extern IntPtr sqlite3_malloc64(ulong bytes);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)]
    private static extern void sqlite3_free(IntPtr ptr);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)]
    private static extern int sqlite3_deserialize(IntPtr db,[MarshalAs(UnmanagedType.LPUTF8Str)] string schema,IntPtr data,long size,long capacity,uint flags);
    private static void CloseCurrent()
    {
        if(connection!=IntPtr.Zero)
        {
            Check(connection,sqlite3_close(connection));
            connection=IntPtr.Zero;
        }
        if(residentBytes!=IntPtr.Zero){sqlite3_free(residentBytes);residentBytes=IntPtr.Zero;}
        connectionPath=null;
        cache.Clear();
    }
    internal static long WarmMemory(string path)
    {
        lock(Sync)if(connectionPath==path&&residentBytes!=IntPtr.Zero)return 0;
        string compact=Path.Combine(Path.GetDirectoryName(path),"ecdict.lookup.db");
        string source=File.Exists(compact)?compact:path;
        IntPtr data=IntPtr.Zero,db=IntPtr.Zero;
        try
        {
            using(var f=new FileStream(source,FileMode.Open,FileAccess.Read,FileShare.Read,1024*1024,FileOptions.SequentialScan))
            {
                long n=f.Length;
                if(n<100||n>int.MaxValue)throw new InvalidDataException("Unsupported dictionary size");
                data=sqlite3_malloc64((ulong)n);
                if(data==IntPtr.Zero)throw new OutOfMemoryException("Dictionary snapshot");
                var buffer=new byte[1024*1024];
                int offset=0,count;
                while((count=f.Read(buffer,0,buffer.Length))>0)
                {
                    Marshal.Copy(buffer,0,IntPtr.Add(data,offset),count);
                    offset+=count;
                }
                if(offset!=n)throw new EndOfStreamException();
                int rc=sqlite3_open_v2(":memory:",out db,6,IntPtr.Zero);
                Check(db,rc);
                Check(db,sqlite3_deserialize(db,"main",data,n,n,4));
                if(Find(db,"the")==null)throw new InvalidDataException("Dictionary snapshot check failed");
                lock(Sync)
                {
                    CloseCurrent();
                    connection=db;connectionPath=path;residentBytes=data;
                    db=IntPtr.Zero;data=IntPtr.Zero;
                }
                return n;
            }
        }
        finally
        {
            if(db!=IntPtr.Zero)sqlite3_close(db);
            if(data!=IntPtr.Zero)sqlite3_free(data);
        }
    }
    private static string connectionPath;
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)]
    private static extern int sqlite3_open_v2([MarshalAs(UnmanagedType.LPUTF8Str)] string file,out IntPtr db,int flags,IntPtr vfs);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)]
    private static extern int sqlite3_close(IntPtr db);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)]
    private static extern IntPtr sqlite3_errmsg(IntPtr db);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)]
    private static extern int sqlite3_prepare_v2(IntPtr db,[MarshalAs(UnmanagedType.LPUTF8Str)] string sql,int bytes,out IntPtr statement,IntPtr tail);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)]
    private static extern int sqlite3_bind_text(IntPtr statement,int index,[MarshalAs(UnmanagedType.LPUTF8Str)] string text,int bytes,IntPtr destructor);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)]
    private static extern int sqlite3_step(IntPtr statement);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)]
    private static extern IntPtr sqlite3_column_text(IntPtr statement,int index);
    [DllImport(Sqlite,CallingConvention=CallingConvention.Cdecl)]
    private static extern int sqlite3_finalize(IntPtr statement);
    private static string Read(IntPtr s,int i)=>Marshal.PtrToStringUTF8(sqlite3_column_text(s,i))??"";
    private static void Check(IntPtr db,int rc)
    {
        if(rc!=0)throw new InvalidOperationException("SQLite "+rc+": "+Marshal.PtrToStringUTF8(sqlite3_errmsg(db)));
    }
    private static string[] Find(IntPtr db,string word)
    {
        IntPtr s=IntPtr.Zero;
        try
        {
            Check(db,sqlite3_prepare_v2(db,"SELECT word,phonetic,definition,translation,pos,exchange FROM stardict WHERE word=?1 COLLATE NOCASE",-1,out s,IntPtr.Zero));
            Check(db,sqlite3_bind_text(s,1,word,-1,new IntPtr(-1)));
            int rc=sqlite3_step(s);
            if(rc==101)return null;
            if(rc!=100)Check(db,rc);
            var row=new string[6];
            for(int i=0;i<row.Length;i++)row[i]=Read(s,i);
            return row;
        }
        finally{if(s!=IntPtr.Zero)sqlite3_finalize(s);}
    }
    internal static string Lookup(string path,string word)=>Lookup(path,word,out _);
    internal static string Lookup(string path,string word,out string display)
    {
        return Lookup(path,word,out display,null);
    }
    internal static string Lookup(string path,string word,out string display,Func<bool> cancelled)
    {
        lock(Sync)
        {
            if(cancelled!=null&&cancelled()){display=null;return null;}
            if(connectionPath==path&&cache.TryGetValue(word,out var hit)){display=hit.Display;return hit.Log;}
            string log=LookupCore(path,word,out display);
            if(cache.Count>=8192)cache.Clear();
            cache[word]=(log,display);return log;
        }
    }
    private static string LookupCore(string path,string word,out string display)
    {
        display=word;
        if(!File.Exists(path))return "Dictionary database missing: "+path;
        if(connection==IntPtr.Zero||connectionPath!=path)
        {
            CloseCurrent();
            int rc=sqlite3_open_v2(path,out connection,1,IntPtr.Zero);
            if(rc!=0){try{Check(connection,rc);}finally{if(connection!=IntPtr.Zero)sqlite3_close(connection);connection=IntPtr.Zero;}}
            connectionPath=path;cache.Clear();

        }
        IntPtr db=connection;
        {
            var entry=Find(db,word.Replace('\u2019','\''));
            if(entry==null){display=word+"\n\u672a\u6536\u5f55";return "No ECDICT entry: "+word;}
            var output=new StringBuilder("ECDICT: "+word);
            Append(output,entry);
            var visible=new StringBuilder();
            AppendDisplay(visible,entry,false);
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase){entry[0]};
            foreach(string pair in entry[5].Split('/'))
            {
                if(!pair.StartsWith("0:",StringComparison.Ordinal))continue;
                string lemma=pair.Substring(2);
                if(!seen.Add(lemma))continue;
                var original=Find(db,lemma);
                if(original!=null){output.Append("\nLEMMA: "+lemma);Append(output,original);visible.Append("\n\n");AppendDisplay(visible,original,true);}
            }
            display=visible.ToString();
            return output.ToString();
        }
    }
    private static void AppendDisplay(StringBuilder output,string[] row,bool lemma)
    {
        if(lemma)output.Append("<color=#A69A89><size=80%>\u539f\u5f62</size></color>  <color=#E2AD7A><b>"+row[0]+"</b></color>");
        else output.Append(row[0]);
        if(row[1].Length>0)output.Append("\n<size=90%><color=#AFA494>/"+row[1].Trim('/').Trim()+"/</color></size>");
        string meanings=row[3].Length>0?row[3]:row[2];
        foreach(string line in meanings.Replace("\\n","\n").Split('\n'))
        {
            if(string.IsNullOrWhiteSpace(line))continue;
            var m=System.Text.RegularExpressions.Regex.Match(line,@"^\s*((?:n|v|vt|vi|a|adj|ad|adv|prep|pron|conj|interj|int|num|art|aux|pl|abbr)\.)\s*(.*)$",System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            output.Append("\n");
            if(m.Success)output.Append("<color=#D5B38B><size=88%>"+m.Groups[1].Value+"</size></color>  "+m.Groups[2].Value);
            else output.Append(line);
        }
    }
    private static void Append(StringBuilder output,string[] row)
    {
        output.Append("\nENTRY: "+row[0]);
        if(row[1].Length>0)output.Append("\nPHONETIC: "+row[1]);
        if(row[4].Length>0)output.Append("\nPOS: "+row[4]);
        if(row[3].Length>0)output.Append("\nZH: "+row[3].Replace("\\n","\n"));
        if(row[2].Length>0)output.Append("\nEN: "+row[2].Replace("\\n","\n"));
        if(row[5].Length>0)output.Append("\nFORMS: "+row[5]);
    }
}
