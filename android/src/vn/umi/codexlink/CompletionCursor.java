package vn.umi.codexlink;

// One live cursor, scoped to the selected PC and this server instance.
// Snapshot delivery may repeat or arrive out of order during route changes.
final class CompletionCursor {
    private String scope="";
    private long through;
    long advance(String host,String epoch,long next){
        if(host.isEmpty()||epoch.isEmpty()||next<0)return Long.MAX_VALUE;
        String target=host+":"+epoch;
        if(!target.equals(scope)){scope=target;through=next;return Long.MAX_VALUE;}
        if(next<=through)return Long.MAX_VALUE;
        long prior=through;through=next;return prior;
    }
    void reset(){scope="";through=0;}
}
