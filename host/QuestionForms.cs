namespace UmiLink;

internal sealed record QuestionField(string Id,string Header,string Text,bool Secret,string[] Options,string[] Descriptions);
internal sealed record ReplyCard(string Ticket,string Thread,string Project,string Type,string Reason,string Detail,
    QuestionField[] Questions,bool CanAccept,string Source,long Created,string Title="",bool Next=false);

internal static class QuestionForms
{
    // Never let a suggested answer become consent before an explicit selection.
    public static ReplyCard Card(JsonElement request, string project,string type,bool canWrite)
    {
        bool complete=true;
        var questions=request.Values("questions").Take(12).Select(q=>{
            var id=q.Str("id",151);
            var text=q.Str("question",3601);
            var opts=q.Values("options").Take(21).ToArray();
            var labels=opts.Select(o=>o.Str("label",513)).ToArray();
            if(id.Length is 0 or >150||id.Any(char.IsControl)||string.IsNullOrWhiteSpace(text)||text.Length>3600||
                labels.Length>20||labels.Any(l=>string.IsNullOrWhiteSpace(l)||l.Length>512)||labels.Distinct().Count()!=labels.Length)
                complete=false;
            if(q.Is("isSecret"))return new QuestionField(id,"","Câu hỏi riêng tư",true,[],[]);
            return new QuestionField(id,q.Str("header",120),text,false,labels,
                opts.Select(o=>o.Str("description",720)).ToArray());
        }).ToArray();
        var detail=type=="file"?request.Str("grantRoot",1201):request.Str("command",12000);
        var canAccept=type=="question"?complete&&questions.Length>0&&questions.All(q=>!q.Secret)&&
            questions.Length==request.Values("questions").Count()&&questions.DistinctBy(q=>q.Id).Count()==questions.Length:
            canWrite&&!string.IsNullOrWhiteSpace(detail)&&(type=="command"&&detail.Length<12000||type=="file"&&detail.Length<=1200);
        return new(Json.Id(),request.Str("threadId",110),project,type,request.Str("reason",1200),detail,questions,canAccept,"link",Json.Now);
    }
    public static string Answer(JsonElement payload,QuestionField field)
    {
        if(field.Secret)throw new InvalidOperationException("Không nhập thông tin bí mật trên thiết bị khác.");
        var text=payload.Get("answers").Str(field.Id,4097).Trim();
        if(text.Length==0)throw new InvalidOperationException("Hãy trả lời từng câu hỏi trước khi gửi.");
        if(text.Length>4096||text.Contains('\0'))throw new InvalidOperationException("Mỗi câu trả lời dài tối đa 4.096 ký tự.");
        return text;
    }
    public static object Result(JsonElement payload,ReplyCard card,bool canWrite)
    {
        if(payload.Get("accept").ValueKind is not (JsonValueKind.True or JsonValueKind.False))
            throw new InvalidOperationException("Thiếu lựa chọn xác nhận.");
        var yes=payload.Is("accept");
        if(yes&&!card.CanAccept)throw new InvalidOperationException("Không thể xác nhận yêu cầu này từ điện thoại.");
        if(card.Type!="question")
        {
            if(yes&&!canWrite)throw new InvalidOperationException("Dự án đang ở chế độ chỉ đọc.");
            return new {decision=yes?"accept":"decline"};
        }
        var answers=new Dictionary<string,object>();
        if(yes)foreach(var q in card.Questions)answers[q.Id]=new {answers=new[]{Answer(payload,q)}};
        return new {answers};
    }
    public static bool IsResolved(JsonElement requestId,string thread,JsonElement notification)
    {
        var id=notification.Get("requestId");
        return thread==notification.Str("threadId")&&requestId.ValueKind is JsonValueKind.Number or JsonValueKind.String
            && id.ValueKind==requestId.ValueKind&&id.GetRawText()==requestId.GetRawText();
    }
}
