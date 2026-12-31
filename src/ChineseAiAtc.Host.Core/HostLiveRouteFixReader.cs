using System.Text.Json;
using ChineseAiAtc.Core.Models;

namespace ChineseAiAtc.Host.Core;

public enum LiveRouteFixStatus { Matched, PositionConflict, Ambiguous, NotReturned, Unavailable, Unverified }
public sealed record LiveRouteFixMatch(int Index, string Identifier, LiveRouteFixStatus Status, double? DistanceNm);
public sealed record LiveRouteFixReport(IReadOnlyList<LiveRouteFixMatch> Matches)
{
    public bool RetryNeeded => Matches.Any(x => x.Status == LiveRouteFixStatus.Unavailable);
    public string Message
    {
        get
        {
            if (Matches.Count==0) return "OFP 未提供可比对的航路点；未核验全程航路。";
            var matched=Matches.Count(x=>x.Status==LiveRouteFixStatus.Matched);
            var issues=Matches.Where(x=>x.Status!=LiveRouteFixStatus.Matched).Take(8).Select(x=>
                $"{x.Identifier}({x.Status switch {
                    LiveRouteFixStatus.PositionConflict=>"坐标不同",
                    LiveRouteFixStatus.Ambiguous=>"重名冲突",
                    LiveRouteFixStatus.NotReturned=>"未返回",
                    LiveRouteFixStatus.Unavailable=>"查询未完成",
                    _=>"无类型/坐标或超出查询上限"
                }})");
            return $"游戏航路点标识、类型与坐标匹配 {matched}/{Matches.Count}；"
                +(matched==Matches.Count?"":"未匹配示例："+string.Join("、",issues)+"。")
                +"不代表航路连通性、机模 FMS 或完整进近已验证；不自动替换原计划。";
        }
    }
}

/// <summary>Queries only typed fixes listed in the active OFP, never scans the navigation database.
/// Exact candidate identity and a unique location within 1 NM are required. No alias guessing.</summary>
public sealed class HostLiveRouteFixReader(HostPc01BridgeFacilitySource.BridgeRunner runner)
{
    private const int BatchSize=128, MaximumQueries=512;
    private const double MatchNm=1;
    private sealed record Candidate(string Region,double Lat,double Lon);
    private sealed record Reply(bool Complete,IReadOnlyList<Candidate> Candidates);

    private static string? Key(SimBriefNavlogFix fix)
    {
        var type=fix.PointType?.Trim().ToUpperInvariant() switch
        {
            "WPT" or "WAYPOINT" or "FIX" or "INT" or "INTERSECTION" => "W",
            "VOR" or "VORDME" or "VOR/DME" => "V",
            "NDB" => "N",
            _=>null
        };
        var ident=fix.Identifier.Trim().ToUpperInvariant();
        return type is not null && ident.Length is >=1 and <=5
            && ident.All(c=>c is >= 'A' and <= 'Z' or >= '0' and <= '9') ? type+":"+ident : null;
    }

    public async Task<LiveRouteFixReport> CheckAsync(string path,SimBriefPlanResult plan,CancellationToken token)
    {
        var fixes=plan.Navlog.Select((fix,index)=>(Fix:fix,Index:index))
            .Where(x=>!x.Fix.IsPlanningMarker
                && !string.Equals(x.Fix.PointType,"apt",StringComparison.OrdinalIgnoreCase)
                && !string.Equals(x.Fix.PointType,"airport",StringComparison.OrdinalIgnoreCase))
            .ToArray();
        var keys=fixes.Select(x=>Key(x.Fix)).OfType<string>().Distinct(StringComparer.Ordinal)
            .Take(MaximumQueries).ToArray();
        var replies=new Dictionary<string,Reply>(StringComparer.Ordinal);
        foreach(var batch in keys.Chunk(BatchSize))
        {
            token.ThrowIfCancellationRequested();
            using var timeout=CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(20));
            try
            {
                var lines=await runner(path,["--navigation-fixes",..batch],timeout.Token).ConfigureAwait(false);
                foreach(var pair in Parse(lines,batch)) replies.Add(pair.Key,pair.Value);
            }
            catch(OperationCanceledException) when(token.IsCancellationRequested) { throw; }
            catch(Exception) { /* incomplete batch has no usable evidence */ }
        }
        var results=new List<LiveRouteFixMatch>();
        var requested=keys.ToHashSet(StringComparer.Ordinal);
        foreach(var (fix,index) in fixes)
        {
            var key=Key(fix);
            if(key is null || !requested.Contains(key) || fix.LatitudeDegrees is not double lat
                || fix.LongitudeDegrees is not double lon || !Valid(lat,lon))
            { results.Add(new(index,fix.Identifier,LiveRouteFixStatus.Unverified,null)); continue; }
            if(!replies.TryGetValue(key,out var reply) || !reply.Complete)
            { results.Add(new(index,fix.Identifier,LiveRouteFixStatus.Unavailable,null)); continue; }
            var distances=reply.Candidates.Select(c=>Distance(lat,lon,c.Lat,c.Lon)).OrderBy(d=>d).ToArray();
            var near=distances.Count(d=>d<=MatchNm);
            var status=near==1?LiveRouteFixStatus.Matched:near>1?LiveRouteFixStatus.Ambiguous:
                distances.Length==0?LiveRouteFixStatus.NotReturned:LiveRouteFixStatus.PositionConflict;
            results.Add(new(index,fix.Identifier,status,distances.Length==0?null:distances[0]));
        }
        return new(results);
    }

    private static Dictionary<string,Reply> Parse(IReadOnlyList<string> lines,string[] expected)
    {
        var result=new Dictionary<string,Reply>(StringComparer.Ordinal);
        Dictionary<string,Reply> Failed()=>new(StringComparer.Ordinal);
        if(lines.Count>expected.Length+2) return Failed();
        var keys=expected.ToHashSet(StringComparer.Ordinal);
        bool connected=false,ended=false;
        try
        {
            foreach(var line in lines)
            {
                using var document=JsonDocument.Parse(line);
                var row=document.RootElement;
                var type=row.GetProperty("type").GetString();
                if(ended) return Failed();
                if(type=="connection")
                {
                    if(connected || row.GetProperty("status").GetString()!="connected") return Failed();
                    connected=true; continue;
                }
                if(!connected) return Failed();
                if(type=="routeFixResult")
                {
                    if(row.GetProperty("status").GetString()!="complete" || result.Count!=keys.Count) return Failed();
                    ended=true; continue;
                }
                if(type!="routeFix") return Failed();
                var key=row.GetProperty("kind").GetString()+":"+row.GetProperty("ident").GetString();
                var status=row.GetProperty("status").GetString();
                if(!keys.Contains(key) || result.ContainsKey(key) || status is not ("complete" or "unavailable")) return Failed();
                var candidates=new List<Candidate>();
                var values=row.GetProperty("candidates");
                if(values.GetArrayLength()>512 || (status=="unavailable" && values.GetArrayLength()!=0)) return Failed();
                foreach(var candidate in values.EnumerateArray())
                {
                    var region=candidate.GetProperty("region").GetString();
                    var lat=candidate.GetProperty("lat").GetDouble(); var lon=candidate.GetProperty("lon").GetDouble();
                    if(region is null || region.Length>2 || region.Any(c=>c is not (>= 'A' and <= 'Z' or >= '0' and <= '9'))
                        || !Valid(lat,lon)) return Failed();
                    candidates.Add(new(region,lat,lon));
                }
                result.Add(key,new(status=="complete",candidates));
            }
        }
        catch(Exception e) when(e is JsonException or InvalidOperationException or FormatException or KeyNotFoundException)
        { return Failed(); }
        return ended?result:Failed();
    }

    private static bool Valid(double lat,double lon)=>double.IsFinite(lat)&&double.IsFinite(lon)
        && Math.Abs(lat)<=90&&Math.Abs(lon)<=180;
    private static double Distance(double a,double b,double c,double d)
    {
        const double r=Math.PI/180;
        var x=Math.Sin((c-a)*r/2); var y=Math.Sin((d-b)*r/2);
        return 6880.13*Math.Asin(Math.Sqrt(Math.Clamp(x*x+Math.Cos(a*r)*Math.Cos(c*r)*y*y,0,1)));
    }
}
