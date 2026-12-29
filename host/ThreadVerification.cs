using System.Text.Json;

namespace UmiLink;

// Only check the result of an already dispatched operation. These methods
// never issue a delete, archive, unarchive, resume or fork request.
internal static class ThreadVerification
{
    internal static bool Missing(Exception e,string id)
    {
        if(e is not InvalidOperationException||!Guid.TryParseExact(id,"D",out _))return false;
        var text=e.Message.Trim();
        return text.Equals("thread not loaded: "+id,StringComparison.OrdinalIgnoreCase)||
            text.Equals("thread not found: "+id,StringComparison.OrdinalIgnoreCase)||
            text.Equals("no rollout found for thread id "+id,StringComparison.OrdinalIgnoreCase);
    }
    internal static bool EmptyMatch(JsonElement page)=>
        page.Get("data").ValueKind==JsonValueKind.Array&&!page.Values("data").Any()&&
        page.Get("nextCursor").ValueKind is JsonValueKind.Null or JsonValueKind.Undefined;
    internal static bool AtDestination(string action,string id,JsonElement result,Folder folder,string home)
    {
        if(action is not ("archive" or "unarchive")||result.Str("id")!=id||result.Is("ephemeral")||
            !string.Equals(CodexEngine.Normalize(result.Str("cwd",4096)),CodexEngine.Normalize(folder.Path),StringComparison.OrdinalIgnoreCase))return false;
        var file=ActivityView.SessionFile(home,id,result.Str("path",4096));
        return file?.StartsWith(Path.Combine(home,action=="archive"?"archived_sessions":"sessions")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)==true;
    }
    internal static string EventFor(string action)=>action switch{
        "archive"=>"thread/archived","unarchive"=>"thread/unarchived","delete"=>"thread/deleted",_=>""
    };
    internal static async Task<bool> Check(CodexRpc client,string action,string id,Folder folder)
    {
        try{
            var result=await client.Request("thread/read",new{threadId=id,includeTurns=false},7);
            return AtDestination(action,id,result.Get("thread"),folder,DesktopLibrary.Home);
        }catch(InvalidOperationException ex)when(action=="delete"&&Missing(ex,id)){
            // A reader saying "not loaded" by itself is not a deletion receipt.
            // Require an exact lookup to be empty in BOTH libraries.
            foreach(var archived in new[]{true,false}){
                var page=await client.Request("thread/list",new{archived,limit=1,includedThreadIds=new[]{id},
                    modelProviders=Array.Empty<string>(),sourceKinds=new[]{"cli","vscode","appServer","exec"},
                    useStateDbOnly=true,includeAttachedThreads=true},8);
                if(!EmptyMatch(page))return false;
            }
            return true;
        }
    }
    internal static string Classify(Exception e,bool dispatched)
    {
        if(e is InvalidOperationException){
            var msg=e.Message;
            if(msg.Contains("active writer",StringComparison.OrdinalIgnoreCase)||msg.Contains("in progress",StringComparison.OrdinalIgnoreCase))return "busy";
            if(msg.Contains("method not found",StringComparison.OrdinalIgnoreCase)||msg.Contains("unsupported method",StringComparison.OrdinalIgnoreCase))return "version";
            if(msg.Contains("permission denied",StringComparison.OrdinalIgnoreCase)||msg.Contains("access is denied",StringComparison.OrdinalIgnoreCase))return "denied";
        }
        return dispatched?"verify":e is TimeoutException?"timeout":"unavailable";
    }
    internal static string Message(string code)=>code switch{
        ""=>"",
        "busy"=>"Chat đang chạy, đang mở để ghi hoặc có tin chờ gửi.",
        "schedule"=>"Chat còn tin hẹn gửi. Hãy xử lý lịch trước.",
        "stale"=>"Chat đã thay đổi sau khi chọn. Hãy chọn lại.",
        "missing"=>"Chat không còn trong danh sách đã chọn.",
        "denied"=>"PC không còn quyền thực hiện thao tác này.",
        "version"=>"Hãy cập nhật Codex trên PC để dùng thao tác này.",
        "timeout"=>"Đọc chat quá lâu. PC chưa gửi lệnh thay đổi.",
        "verify"=>"Chưa nhận đủ xác nhận từ Codex. Có thể kiểm tra lại tại đây.",
        "sending"=>"Đang xử lý",
        _=>"Không đọc được chat. PC chưa gửi lệnh thay đổi."
    };
}
