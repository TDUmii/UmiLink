package vn.umi.codexlink;

public final class SignalsTest {
    static void require(boolean ok){if(!ok)throw new AssertionError();}
    public static void main(String[] args){
        UpdateClock clock=new UpdateClock();
        require(clock.begin(200,true));
        require(!clock.begin(200,true));
        require(!clock.begin(200+7199999L,true));
        require(clock.remaining(200+7199999L)==1);
        require(clock.begin(200+7200000L,true));
        require(!clock.begin(200+7200001L,true));
        require(clock.begin(200+7200002L,false));
        require(clock.remaining(200+7200002L)==7200000L);
        require(new UpdateClock().begin(200+7200003L,true));
        require(clock.begin(1,true));
        CompletionCursor cursor=new CompletionCursor();
        require(cursor.advance("alpha","epoch",7)==Long.MAX_VALUE);
        require(cursor.advance("alpha","epoch",7)==Long.MAX_VALUE);
        require(cursor.advance("alpha","epoch",9)==7);
        require(cursor.advance("alpha","epoch",8)==Long.MAX_VALUE);
        require(cursor.advance("alpha","epoch",10)==9);
        require(cursor.advance("beta","epoch",9)==Long.MAX_VALUE);
        require(cursor.advance("beta","next",1)==Long.MAX_VALUE);
        require(cursor.advance("beta","next",2)==1);
        cursor.reset();
        require(cursor.advance("beta","next",2)==Long.MAX_VALUE);
        System.out.println("Update timer and completion cursor checks passed");
    }
}
