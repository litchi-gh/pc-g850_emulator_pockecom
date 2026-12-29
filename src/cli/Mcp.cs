// SPDX-License-Identifier: GPL-2.0-or-later
// Copied from PockeCom_PC-E500/Emulator/src/cli/Mcp.cs (2026-12-01, commit d6cb152) and made over for the PC-G850 series.
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace PokeCom;

// An MCP server on stdin and stdout: one JSON-RPC message a line. One machine,
// started the first time a tool needs it and kept until the client goes. Every
// operation of the table is a tool.
/// <summary>MCP サーバー（標準入出力、1行に1つの JSON-RPC）。操作の表の全部がツールになる。</summary>
internal static class Mcp
{
    static readonly string[] Versions=["2025-06-18","2025-03-26","2024-11-05"];
    static readonly JsonSerializerOptions Plain=new(){Encoder=JavaScriptEncoder.UnsafeRelaxedJsonEscaping};

    internal static int Serve(Ops ops) {
        using var input=new StreamReader(Console.OpenStandardInput(),new UTF8Encoding(false));
        using var output=new StreamWriter(Console.OpenStandardOutput(),new UTF8Encoding(false)){AutoFlush=true,NewLine="\n"};
        while(input.ReadLine() is string line) {
            if(line.Length==0)continue;
            JsonNode? message;
            try {message=JsonNode.Parse(line);}
            catch(JsonException e){Send(output,Error(null,-32700,e.Message));continue;}
            if(message is not JsonObject o){Send(output,Error(null,-32600,"Invalid request"));continue;}
            // A notification (no id) is not answered. A message the parser took but its object cannot
            // read (the same name twice) is answered as invalid; the server and its machine go on.
            // 通知（id がない）には答えない。読めない要求（同じ名前が 2 つあるなど）は不正と答え、サーバーと本体は続ける。
            JsonNode? id=null;
            try {
                if(!o.TryGetPropertyValue("id",out id) || id is null)continue;
                Send(output,Answer(ops,o,id.DeepClone()));
            }
            // InvalidOperationException: a lone UTF-16 surrogate (\ud800) in the id, the method or a name cannot be read as text.
            // InvalidOperationException は、id・method・名前にある片割れのサロゲート（\ud800）を文字にできないとき。
            catch(Exception e) when (e is ArgumentException or InvalidOperationException or JsonException or FormatException) {Send(output,Error(null,-32600,"Invalid request: "+e.Message));}
        }
        return 0;
    }
    static void Send(StreamWriter output,JsonObject message)=>output.WriteLine(message.ToJsonString(Plain));
    static JsonObject Error(JsonNode? id,int code,string text)=>new(){["jsonrpc"]="2.0",["id"]=id,["error"]=new JsonObject{["code"]=code,["message"]=text}};
    static string? Text(JsonNode? n)=>n is JsonValue v && v.TryGetValue(out string? s)?s:null;
    static JsonObject Words(string text,bool error=false) {
        var r=new JsonObject{["content"]=new JsonArray(new JsonObject{["type"]="text",["text"]=text})};
        if(error)r["isError"]=true;
        return r;
    }
    static JsonObject Answer(Ops ops,JsonObject o,JsonNode id) {
        string method=Text(o["method"]) ?? "";
        var p=o["params"] as JsonObject ?? [];
        JsonObject Result(JsonObject r)=>new(){["jsonrpc"]="2.0",["id"]=id,["result"]=r};
        switch(method) {
        case "initialize":
            string asked=Text(p["protocolVersion"]) ?? "";
            return Result(new JsonObject{
                ["protocolVersion"]=Versions.Contains(asked)?asked:Versions[0],
                ["capabilities"]=new JsonObject{["tools"]=new JsonObject()},
                ["serverInfo"]=new JsonObject{["name"]="pokecom-g850",["version"]=typeof(Mcp).Assembly.GetName().Version?.ToString(3)},
                ["instructions"]="Drives a SHARP PC-G850 series pocket computer emulator (the PC-E200/E220, G802, G813 and G815 ROMs too): a Z80, a 144x48 dot LCD (24x6 characters; 24x4 on the others), BASIC, the TEXT editor, a machine-language monitor, a key matrix and a CE-126P printer. It runs as fast as the PC goes, so seconds are emulated time. run is the usual way to try a program. Letters are typed as capitals. Machine code lives in the machine-code area from 0100h (the monitor's USER; reserve sets it), and run and load reserve it up to the code."
            });
        case "ping":return Result([]);
        case "tools/list":
            var list=new JsonArray();
            foreach(var op in ops.All)list.Add(new JsonObject{["name"]=op.Name,["description"]=op.About,["inputSchema"]=Schema(op)});
            return Result(new JsonObject{["tools"]=list});
        case "tools/call":
            string name=Text(p["name"]) ?? "";
            if(ops.All.FirstOrDefault(t=>t.Name==name) is not Op tool)return Error(id,-32602,$"Unknown tool: {name}");
            try {
                // Standard input is the client's own line here.
                if(Text((p["arguments"] as JsonObject)?["file"])=="-")throw new ArgumentException("file cannot be standard input here: give program");
                return Result(Show(ops,ops.Do(tool,Arguments(tool,p["arguments"] as JsonObject ?? []))));
            }
            // What a tool could not do is told to the caller, not a failure of the server.
            catch(Exception e) when (e is not OutOfMemoryException) {return Result(Words(e.Message,true));}
        default:return Error(id,-32601,$"Unknown method: {method}");
        }
    }
    static Values Arguments(Op op,JsonObject given) {
        var list=new List<KeyValuePair<string,object>>();
        foreach(var (name,node) in given) {
            if(node is null)continue;
            object value=node switch{
                JsonArray a=>a.Select(x=>Text(x) ?? throw new ArgumentException($"{name} must be a list of texts.")).ToArray(),
                JsonValue v when v.TryGetValue(out string? s)=>s,
                JsonValue v when v.TryGetValue(out bool b)=>b,
                JsonValue v when v.TryGetValue(out double d)=>d,
                _=>throw new ArgumentException($"{name} is not a value this tool takes.")
            };
            list.Add(new(name,value));
        }
        return new Values(op,list);
    }
    static JsonObject Show(Ops ops,Reply r) {
        var b=new StringBuilder(r.Text);
        if(r.Show) {
            if(b.Length>0)b.Append('\n');
            b.Append("Screen:\n").Append(ops.Machine.Screen()).Append("\nSymbols: ").Append(string.Join(" ",ops.Machine.Symbols()));
        }
        var result=Words(b.ToString());
        if(r.Picture is byte[] png)((JsonArray)result["content"]!).Add(new JsonObject{["type"]="image",["data"]=Convert.ToBase64String(png),["mimeType"]="image/png"});
        return result;
    }
    static JsonObject Schema(Op op) {
        var properties=new JsonObject();var required=new JsonArray();
        foreach(var f in op.Fields) {
            var p=new JsonObject{["description"]=f.About};
            switch(f.Kind) {
            case Kind.List:p["type"]="array";p["items"]=new JsonObject{["type"]="string"};break;
            case Kind.Number:p["type"]="number";break;
            case Kind.Integer:p["type"]="integer";break;
            case Kind.Flag:p["type"]="boolean";break;
            default:p["type"]="string";break;
            }
            properties[f.Name]=p;if(f.Required)required.Add(f.Name);
        }
        return new JsonObject{["type"]="object",["properties"]=properties,["required"]=required};
    }
}
