record ApiQuota(int Remaining,int Limit,DateTimeOffset Reset,DateTimeOffset PauseUntil,DateTimeOffset Checked);
record ReleaseSnapshot(Release Value,DateTimeOffset At,string ETag);
class ApiFailure(string status,string details):Exception(status+" · "+details){
 public string Status=>status;
}
partial class Engine {
 readonly SemaphoreSlim apiGate=new(1,1);
 internal Func<HttpRequestMessage,CancellationToken,Task<HttpResponseMessage>> TestRequest;
 internal Func<DateTimeOffset> Clock=()=>DateTimeOffset.UtcNow;
 string scope;
 ApiQuota quota;
 public bool LocalOnly; public string QuotaError=""; public bool NeedsQuotaRefresh=>quota!=null&&!Paused&&(quota.Reset<=Clock()||quota.PauseUntil>quota.Checked);
 public HashSet<string> Cached=new(StringComparer.OrdinalIgnoreCase);
 void InitApi(){
 var encrypted=Db.Read("token","");
 TokenUnavailable=false;try{_=UnprotectToken(encrypted);}catch(CryptographicException){TokenUnavailable=true;encrypted="";}
 scope=encrypted==""?"public":Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(encrypted)));
 quota=Db.Read<ApiQuota>("quota/"+scope,null);
 Cached.Clear();Releases.Clear();QuotaError="";
 }
 string CacheKey(Repo r)=>"release/"+scope+"/"+r.Id.ToLowerInvariant()+(r.Pre?"/all":"/stable");
 internal ReleaseSnapshot Snapshot(Repo r)=>Db.Read<ReleaseSnapshot>(CacheKey(r),null);
 public bool Paused=>quota!=null&&quota.PauseUntil>Clock();
 public string QuotaText {
 get{
 if(quota==null)return "GitHub API  ·  "+(QuotaError==""?"额度待查询":QuotaError);
 var now=Clock();var until=Paused?quota.PauseUntil:quota.Reset;
 if(until<=now)return "GitHub API  ·  待刷新";
 var remaining=quota.Reset<=now||quota.Remaining<0?"未知":$"{quota.Remaining} / {quota.Limit}";
 return $"API 剩余  {remaining}\n{(Paused?"暂停至":"重置于")} {until.ToLocalTime():HH:mm:ss}\n倒计时  {(until-now):hh\\:mm\\:ss}";
 }}
 public string PauseMessage=>quota==null?"":$"暂停 API 请求，预计 {quota.PauseUntil.ToLocalTime():HH:mm:ss} 恢复";
 void CheckPause(){if(Paused)throw new ApiFailure("API 限流",PauseMessage);}
 void Remember(ApiQuota value){QuotaError="";quota=value;Db.Save("quota/"+scope,value);}
 static long Header(HttpResponseMessage m,string name,long fallback=-1)=>
 m.Headers.TryGetValues(name,out var values)&&long.TryParse(values.FirstOrDefault(),out long n)?n:fallback;
 void Observe(HttpResponseMessage response,string body){
 var now=Clock();
 int code=(int)response.StatusCode;
 var remaining=(int)Header(response,"X-RateLimit-Remaining");
 var total=(int)Header(response,"X-RateLimit-Limit",quota?.Limit??-1);
 var seconds=Header(response,"X-RateLimit-Reset");
 var reset=seconds>0?DateTimeOffset.FromUnixTimeSeconds(seconds):quota?.Reset??now;
 var retry=response.Headers.RetryAfter;
 var after=retry?.Date??now.Add(retry?.Delta??TimeSpan.Zero);
 bool rejected=code==429||code==403&&(remaining==0||retry!=null||body.Contains("rate limit",StringComparison.OrdinalIgnoreCase)||body.Contains("abuse detection",StringComparison.OrdinalIgnoreCase));
 if(remaining>=0||rejected){
 var pause=DateTimeOffset.MinValue;
 if(remaining==0||rejected){
 pause=remaining==0&&reset>now?reset:now;
 if(after>pause)pause=after;
 if(pause<=now)pause=now.AddMinutes(1);
 }
 Remember(new(remaining,total,reset,pause,now));
 }
 if(rejected)throw new ApiFailure("API 限流",PauseMessage);
 if(code==401)throw new ApiFailure("认证失败","请检查 GitHub Token");
 if(code==403)throw new ApiFailure("访问受限","GitHub 拒绝访问，请检查仓库权限");
 if(code==404)throw new ApiFailure("仓库或版本不可用","请核对仓库、权限及发布渠道");
 if(code!=304)response.EnsureSuccessStatusCode();
 }
 async Task<(string body,string etag,bool unchanged)> Request(string path,string etag,Config cfg,CancellationToken ct){
 CheckPause();
 using var client=Client(cfg);
 using var req=new HttpRequestMessage(HttpMethod.Get,"https://api.github.com/"+path);
 var requestedScope=scope;var token=Token;
 if(token!="")req.Headers.Authorization=new("Bearer",token);
 if(!string.IsNullOrEmpty(etag))req.Headers.IfNoneMatch.ParseAdd(etag);
 using var result=await (TestRequest==null?client.SendAsync(req,ct):TestRequest(req,ct));
 string body=await result.Content.ReadAsStringAsync(ct);
 if(requestedScope!=scope)throw new ApiFailure("认证失败","凭据已变更，请重新检查"); Observe(result,body);
 return (body,result.Headers.ETag?.ToString(),result.StatusCode==HttpStatusCode.NotModified);
 }
 public async Task RefreshQuota(Config cfg=null,bool automatic=false){
 await apiGate.WaitAsync();
 try{
 if(automatic&&(Paused||!NeedsQuotaRefresh&&quota!=null&&quota.Reset>Clock()&&Clock()-quota.Checked<TimeSpan.FromMinutes(5)))return;
 var response=await Request("rate_limit",null,cfg,default);
 using var doc=JsonDocument.Parse(response.body);
 var core=doc.RootElement.GetProperty("resources").GetProperty("core");
 int left=core.GetProperty("remaining").GetInt32();
 var reset=DateTimeOffset.FromUnixTimeSeconds(core.GetProperty("reset").GetInt64());
 Remember(new(left,core.GetProperty("limit").GetInt32(),reset,left==0?reset:DateTimeOffset.MinValue,Clock()));
 }catch(Exception ex){QuotaError=Failure(ex);throw;}finally{apiGate.Release();}
 }
 public async Task<Release> Fetch(Repo r,Config cfg=null,CancellationToken ct=default,bool fresh=false){
 if(!Valid(r.Id))throw new ArgumentException("请填写 owner/repo");
 await apiGate.WaitAsync(ct);
 try{
 var key=CacheKey(r);var saved=Snapshot(r);
 Cached.Remove(r.Id);
 CheckPause();
 if(!fresh&&saved!=null&&Clock()>=saved.At&&Clock()-saved.At<TimeSpan.FromMinutes(10)){
 Cached.Add(r.Id);return saved.Value;
 }
 var response=await Request($"repos/{r.Id}/releases"+(r.Pre?"?per_page=30":"/latest"),saved?.ETag,cfg,ct);
 Release value=response.unchanged?saved?.Value:r.Pre?
 JsonSerializer.Deserialize<Release[]>(response.body).FirstOrDefault(x=>!x.draft):JsonSerializer.Deserialize<Release>(response.body);
 if(value==null)throw new ApiFailure("仓库或版本不可用","未找到公开发布版本");
 Db.Save(key,new ReleaseSnapshot(value,Clock(),response.unchanged?saved.ETag:response.etag));
 return value;
 }finally{apiGate.Release();}
 }
 public static string Failure(Exception ex)=>ex switch{
 ApiFailure api=>api.Status,
 HttpRequestException h when h.StatusCode!=null=>"GitHub 服务异常",
 HttpRequestException or OperationCanceledException=>"网络异常",
 JsonException=>"发布信息异常",
 IOException or UnauthorizedAccessException=>"目录或文件异常",
 _=>"检查失败"
 };
 public static bool Problem(string s)=>s is "API 限流" or "网络异常" or "GitHub 服务异常" or "发布信息异常" or "目录或文件异常" or "访问受限" or "认证失败" or "仓库或版本不可用" or "检查失败" or "未匹配安装包" or "未全部完成";
}


