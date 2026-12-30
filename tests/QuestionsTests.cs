using UmiLink;
namespace UmiLink.Tests;

public class QuestionsTests
{
    static JsonElement Element(object value)=>JsonSerializer.SerializeToElement(value,Json.Options);
    static ReplyCard Example(bool secret=false)=>QuestionForms.Card(Element(new {
        threadId="umi-q-thread",
        questions=new object[]{
            new {id="colour",header="Màu sắc",question="Chọn màu nào?",isSecret=secret,
                options=new[]{new {label="Xanh",description="Màu sáng"},new {label="Tím",description="Màu tối"}}},
            new {id="notes",question="Còn lưu ý gì?"}
        }
    }),"project-a","question",false);
    [Fact]
    public void ReadOnlyThreadsCanAnswerEveryQuestionWithoutGrantingWrite()
    {
        var card=Example();
        Assert.True(card.CanAccept);
        Assert.Equal("question",card.Type);
        Assert.Equal("link",card.Source);
        Assert.Equal("Màu tối",card.Questions[0].Descriptions[1]);
        Assert.Equal("Tím",card.Questions[0].Options[1]);
        var reply=Element(new{accept=true,answers=new{colour="Tím",notes="  Giữ nguyên chữ Việt!  ",other="ignored"}});
        var response=Element(QuestionForms.Result(reply,card,false)).Get("answers");
        Assert.Equal("Tím",response.Get("colour").Values("answers").Single().GetString());
        Assert.Equal("Giữ nguyên chữ Việt!",response.Get("notes").Values("answers").Single().GetString());
        Assert.Equal(2,response.EnumerateObject().Count());
    }
    [Fact]
    public void RequireAnExplicitChoiceAndValidateAllFields()
    {
        var card=Example();
        foreach(var p in new object[]{
            new {},new {accept="yes"},new{accept=true,answers=new{colour="Xanh"}},
            new {accept=true,answers=new{colour="Xanh",notes="  "}},
            new {accept=true,answers=new{colour="Xanh",notes=new string('a',4097)}},
            new {accept=true,answers=new{colour="\0",notes="ok"}}
        }) Assert.Throws<InvalidOperationException>(()=>QuestionForms.Result(Element(p),card,false));
        var skip=Element(QuestionForms.Result(Element(new{accept=false,answers=new{colour="Tím"}}),card,false));
        Assert.Empty(skip.Get("answers").EnumerateObject());
        var secret=Example(true);
        Assert.False(secret.CanAccept);
        Assert.Throws<InvalidOperationException>(()=>QuestionForms.Result(Element(new{accept=true}),secret,true));
        Assert.NotEqual(Example().Ticket,card.Ticket);
    }
    [Fact]
    public void CannotEscalateOrGrantFromATruncatedCommand()
    {
        var request=Element(new{threadId="umi-q-thread",command="dotnet test"});
        var card=QuestionForms.Card(request,"project-a","command",true);
        Assert.False(QuestionForms.Card(request,"project-a","command",false).CanAccept);
        Assert.False(QuestionForms.Card(Element(new{command=new string('x',12001)}),"a","command",true).CanAccept);
        Assert.True(card.CanAccept);
        Assert.Throws<InvalidOperationException>(()=>QuestionForms.Result(Element(new{accept=true}),card,false));
        Assert.Equal("accept",Element(QuestionForms.Result(Element(new{accept=true}),card,true)).Str("decision"));
        Assert.Equal("decline",Element(QuestionForms.Result(Element(new{accept=false}),card,false)).Str("decision"));
    }
    [Fact]
    public void RedactSecretFieldsAndRejectIncompleteOrAmbiguousForms()
    {
        var field=Example(true).Questions[0];
        Assert.True(field.Secret);
        Assert.Empty(field.Options);
        Assert.Empty(field.Descriptions);
        Assert.DoesNotContain("Chọn màu",field.Text);
        static bool Can(object[] fields)=>QuestionForms.Card(Element(new{questions=fields}),"project","question",true).CanAccept;
        var one=new {id="q",question="Tiếp tục?"};
        Assert.False(Can([one,one]));
        Assert.False(Can(Enumerable.Repeat<object>(one,13).ToArray()));
        Assert.False(Can([new {id=new string('a',151),question="Tiếp tục?"}]));
        Assert.False(Can([new {id="q",question=new string('x',3601)}]));
        Assert.False(Can([new {id="q",question="?",options=new[]{new{label=new string('x',513)}}}]));
        Assert.False(QuestionForms.Card(Element(new{grantRoot=new string('x',1201)}),"p","file",true).CanAccept);
        Assert.True(QuestionForms.Card(Element(new{grantRoot="project"}),"p","file",true).CanAccept);
    }
    [Fact]
    public void ResolutionRequiresMatchingThreadAndTypedRequestId()
    {
        var resolved=Element(new{threadId="t",requestId=22});
        Assert.True(QuestionForms.IsResolved(Element(22),"t",resolved));
        Assert.False(QuestionForms.IsResolved(Element(22),"other",resolved));
        Assert.False(QuestionForms.IsResolved(Element("22"),"t",resolved));
        Assert.False(QuestionForms.IsResolved(Element(23),"t",resolved));
        Assert.False(QuestionForms.IsResolved(default,"t",Element(new{threadId="t"})));
        Assert.True(QuestionForms.IsResolved(Element("abc"),"t",Element(new{threadId="t",requestId="abc"})));
    }
    [Fact]
    public void DesktopCardNeedsAnIdentifiableQuestionAndAStableTarget()
    {
        const string prompt="Bạn chọn phiên bản nào?";
        var title="Câu hỏi Bỏ qua "+prompt+" Bỏ qua Gửi";
        Assert.True(DesktopQuestions.IsQuestion(title,prompt,"Gửi",true));
        Assert.True(DesktopQuestions.IsQuestion("Question Skip Choose a build? Skip Submit","Choose a build?","Submit",true));
        Assert.False(DesktopQuestions.IsQuestion(title,"Câu mới","Gửi",true));
        Assert.False(DesktopQuestions.IsQuestion(title,prompt,"Gửi",false));
        Assert.False(DesktopQuestions.IsQuestion("Tin nhắn "+prompt,prompt,"Gửi",true));
        Assert.False(DesktopQuestions.IsQuestion(title,prompt,"Xóa",true));
        var k=DesktopQuestions.Key([1,2],"Document",prompt,["a","b"]);
        Assert.StartsWith("desk-",k);
        Assert.Equal(k,DesktopQuestions.Key([1,2],"Document",prompt,["a","b"]));
        Assert.NotEqual(k,DesktopQuestions.Key([1,2],"Document",prompt,["b","a"]));
        Assert.NotEqual(k,DesktopQuestions.Key([1,2],"Other",prompt,["a","b"]));
        Assert.NotEqual(k,DesktopQuestions.Key([1,3],"Document",prompt,["a","b"]));
    }
    [Fact]
    public void EnableQuestionsOnlyInTheManagedThreadConfig()
    {
        var model=new ModelOptions("sample","Sample",["persistent"],"persistent",true,["priority"],"priority");
        foreach(string effort in new[]{"","persistent"}){
            var request=new Dictionary<string,object?>();
            model.Apply(request,effort,"priority",false);
            var config=Element(request).Get("config");
            Assert.True(config.Is("features.default_mode_request_user_input"));
            Assert.Equal(effort,config.Str("model_reasoning_effort"));
            Assert.Equal("priority",request["serviceTier"]);
            var turn=new Dictionary<string,object?>();
            model.Apply(turn,effort,"default",true);
            Assert.False(turn.ContainsKey("config"));
            Assert.Equal(effort,Element(turn).Str("effort"));
            Assert.Equal("default",turn["serviceTier"]);
        }
    }
    [Fact]
    public void AnUnchangedFreeAnswerMayBeRetriedButOtherDraftsRemainUntouched()
    {
        const string answer="Chọn cấu hình khác\nMức rất cao ✨";
        Assert.True(DesktopQuestions.CanUseDraft("",answer,true));
        Assert.True(DesktopQuestions.CanUseDraft(answer.Replace("\n","\r\n")+"\u200b",answer,true));
        Assert.False(DesktopQuestions.CanUseDraft("đang soạn",answer,true));
        Assert.False(DesktopQuestions.CanUseDraft(answer,answer,false));
        Assert.False(DesktopQuestions.CanUseDraft(answer,"",false));
        Assert.Equal(answer,DesktopQuestions.NormalizeAnswer(" "+answer.Replace("\n","\r")+"\u200b\n"));
    }
    [Fact]
    public void BackgroundAnswersAreLimitedToOneExplicitDesktopChoice()
    {
        var q=new QuestionField("reply","","Chọn phương án nào?",false,["Chọn A","Chọn B"],[]);
        var card=new ReplyCard("desk-demo","thread","project","question","","",[q],true,"desktop",1);
        JsonElement Payload(string text,bool custom=false,bool accept=true)=>Element(new{accept,custom=new{reply=custom},answers=new{reply=text}});
        var choice=Payload("Chọn B");
        Assert.True(DesktopQuestions.DirectChoice(card,choice));
        Assert.False(DesktopQuestions.DirectChoice(card,Payload("Chọn B",true)));
        Assert.False(DesktopQuestions.DirectChoice(card,Payload("Chọn B",false,false)));
        Assert.False(DesktopQuestions.DirectChoice(card,Payload("Lựa chọn khác")));
        Assert.False(DesktopQuestions.DirectChoice(card with{Source="link"},choice));
        Assert.False(DesktopQuestions.DirectChoice(card with{Type="command"},choice));
        Assert.False(DesktopQuestions.DirectChoice(card with{Questions=[q with{Secret=true}]},choice));
        Assert.False(DesktopQuestions.DirectChoice(card with{Questions=[q with{Options=["Chọn B","Chọn B"]}]},choice));
        Assert.False(DesktopQuestions.DirectChoice(card with{Questions=[q,q]},choice));
    }
    [Fact]
    public void OneForegroundChoiceBindsDeviceRouteFormAndSelectionForOneMinute()
    {
        var offers=new ChoiceConfirmation();
        string Issue()=>offers.Issue("phone",true,"ticket-1",1,10000);
        bool Use(string token)=>offers.Consume("phone",true,"ticket-1",1,token,15000);
        var first=Issue();
        Assert.False(offers.Consume("other",true,"ticket-1",1,first,15000));
        Assert.True(Use(first));Assert.False(Use(first));
        Assert.False(offers.Consume("phone",false,"ticket-1",1,Issue(),15000));
        Assert.False(offers.Consume("phone",true,"ticket-2",1,Issue(),15000));
        Assert.False(offers.Consume("phone",true,"ticket-1",0,Issue(),15000));
        Assert.False(offers.Consume("phone",true,"ticket-1",1,Issue(),70001));
        Assert.False(offers.Consume("phone",true,"ticket-1",1,Issue(),9999));
        var stale=Issue();Issue();Assert.False(Use(stale));
        var revoked=Issue();offers.Revoke("phone");Assert.False(Use(revoked));
        var closed=Issue();offers.Clear();Assert.False(Use(closed));
    }
    [Fact]
    public void AHiddenOrUnchangedQuestionIsNotASuccessfulAnswer()
    {
        Assert.False(DesktopQuestions.Advanced(false,false,false,false,true));
        Assert.False(DesktopQuestions.Advanced(true,true,false,false,true));
        Assert.False(DesktopQuestions.Advanced(true,false,true,false,true));
        Assert.False(DesktopQuestions.Advanced(true,false,false,false,false));
        Assert.True(DesktopQuestions.Advanced(true,false,false,false,true));
        Assert.True(DesktopQuestions.Advanced(true,false,true,true,false));
    }
}
