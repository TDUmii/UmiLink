// Optional end-to-end fixture. Codex is real, its model endpoint is loopback.
import {spawn} from 'node:child_process'
import {createServer} from 'node:http'
import {mkdtempSync, mkdirSync, writeFileSync, existsSync, realpathSync, lstatSync} from 'node:fs'
import {rm} from 'node:fs/promises'
import {join, resolve, dirname, basename} from 'node:path'
import {setTimeout as delay} from 'node:timers/promises'
import assert from 'node:assert/strict'

const count=Number(process.argv[2]||3)
assert.ok(Number.isInteger(count)&&count>=3&&count<=24)
const scenario=process.argv[3]||'idle'
assert.ok(['idle','mixed','same','barrier','burst','manual','question','owned','parallel','parallel-first','desktop','handoff','composer'].includes(scenario))
if(scenario==='desktop'||scenario==='handoff')assert.equal(count,3)
const parallel=scenario==='parallel'||scenario==='parallel-first'
const scratch=resolve('.local')
mkdirSync(scratch,{recursive:true})
assert.equal(realpathSync(scratch),scratch)
const root=mkdtempSync(join(scratch,'umi-timer-test-'))
const home=join(root,'codex')
mkdirSync(home)
let responses=0
let skillInvoked=false
let answered=false,steered=false,independent=0
const batch=Promise.withResolvers()
let firstPost=0
const server=createServer(async(req,res)=>{
  if(req.method!=='POST'||req.url!=='/v1/responses'){
    res.writeHead(200,{'Content-Type':'application/json'});res.end('{"data":[]}');return
  }
  let body=''
  for await(const chunk of req)if(scenario==='question'||scenario==='owned'||parallel||scenario==='composer')body+=chunk
  const n=++responses
  if(scenario==='composer'&&n>count)skillInvoked=body.includes('fixture-skill-private-body')&&body.includes('Read @notes.txt using $umi-demo')
  const emit=(type,body)=>res.write('event: '+type+'\ndata: '+JSON.stringify({type,...body})+'\n\n')
  res.writeHead(200,{'Content-Type':'text/event-stream','Cache-Control':'no-cache'})
  emit('response.created',{response:{id:'resp_'+n,status:'in_progress'}})
  if((scenario==='question'||scenario==='owned'||parallel)&&n===count+1){
    const args={questions:[{id:'choice',header:'Fixture',question:'Chọn màu nào?',options:[
      {label:'Xanh',description:'A'},{label:'Tím',description:'B'}]}]}
    const item={type:'function_call',id:'fc_fixture',name:'request_user_input',call_id:'ask_fixture',arguments:JSON.stringify(args),status:'completed'}
    emit('response.output_item.added',{item:{...item,status:'in_progress',arguments:''},output_index:0})
    emit('response.output_item.done',{item,output_index:0})
    emit('response.completed',{response:{id:'resp_'+n,status:'completed',output:[item],usage:{input_tokens:10,output_tokens:4,total_tokens:14}}})
    res.end();return
  }
  if((scenario==='question'||scenario==='owned'||parallel)&&n>count+1&&body.includes('ask_fixture')){
    const response=JSON.parse(body).input.find(t=>t.type==='function_call_output'&&t.call_id==='ask_fixture')
    if(response){
      assert.deepEqual(JSON.parse(response.output),{answers:{choice:{answers:['Tím']}}})
      answered=true
    }
    if(body.includes('held-extra'))steered=true
  }
  if(parallel&&body.includes('independent-')){
    assert.equal(body.includes('timer-seed'),scenario==='parallel','only completed history should be inherited')
    assert.ok(!body.includes('ask_fixture')&&!body.includes('fixture-question'),'unfinished question must not be copied')
    assert.equal(answered,false)
    if(++independent===2)batch.resolve()
    await batch.promise
  }
  if(n>count&&scenario==='barrier'){
    if(!firstPost)firstPost=Date.now()
    if(n===count*2){
      console.log(count+' concurrent scheduled turns arrived before the first reply, spread '+(Date.now()-firstPost)+' ms.')
      batch.resolve()
    }
    await batch.promise
  }else if(n>count)await delay(scenario==='handoff'?3300:n===count+1?(scenario==='mixed'?13500:2000):300)
  if(res.destroyed)return
  const item={id:'msg_'+n,type:'message',role:'assistant',phase:'final_answer',content:[{type:'output_text',text:'fixture-response'}]}
  emit('response.output_item.done',{item,output_index:0})
  emit('response.completed',{response:{id:'resp_'+n,status:'completed',output:[item],usage:{input_tokens:10,output_tokens:4,total_tokens:14}}})
  res.end()
})
try{
  await new Promise((ok,fail)=>server.once('error',fail).listen(0,'127.0.0.1',ok))
  if(scenario==='composer'){
    const skill=join(home,'skills','umi-demo')
    mkdirSync(skill,{recursive:true})
    writeFileSync(join(skill,'SKILL.md'),'---\nname: umi-demo\ndescription: Umi Link test skill for synthetic notes.\n---\n\nfixture-skill-private-body\n')
  }
  writeFileSync(join(home,'config.toml'),[
    'model = "gpt-5.4"','model_provider = "timer_fixture"','check_for_update_on_startup = false',
    '[model_providers.timer_fixture]','name = "Umi timer fixture"','base_url = "http://127.0.0.1:'+server.address().port+'/v1"',
    'wire_api = "responses"','requires_openai_auth = false','[features]','default_mode_request_user_input = true','shell_snapshot = false','plugins = false','[analytics]','enabled = false'
  ].join('\n'))
  const env={...process.env}
  for(const key of Object.keys(env))if(/^(CODEX_|OPENAI_)/i.test(key))delete env[key]
  Object.assign(env,{CODEX_HOME:home,UMI_TEST_SCHEDULE:'local',UMI_TEST_CHAT_COUNT:String(count),UMI_TEST_SCENARIO:scenario})
  const sdk=resolve('.local/dotnet10')
  if(existsSync(join(sdk,'dotnet.exe'))){env.DOTNET_ROOT=sdk;env.Path=sdk+';'+(env.Path||env.PATH)}
  const child=spawn('dotnet',['test','tests/UmiLink.Tests.csproj','--no-restore','-c','Release','--nologo',
    '--filter','FullyQualifiedName~ScheduleIntegration','--logger','console;verbosity=detailed'],{env,windowsHide:true,stdio:'inherit'})
  const code=await new Promise((ok,fail)=>{child.once('exit',ok);child.once('error',fail)})
  assert.equal(code,0)
  if(scenario==='owned'||scenario==='question'||parallel)assert.ok(answered,'expected the precise user-selected answer')
  if(parallel)assert.equal(independent,2)
  if(scenario==='owned')assert.ok(steered,'expected the extra instruction on the same turn')
  if(scenario==='composer')assert.ok(skillInvoked,'Codex must load the selected local skill for the submitted prompt')
  assert.equal(responses,parallel?count+4:scenario==='owned'?count+2:scenario==='desktop'?count+6:scenario==='composer'?count+1:count*2+(scenario==='mixed'?1:scenario==='question'?3:0))
  console.log('Verified '+(parallel?3:scenario==='owned'||scenario==='composer'?1:scenario==='desktop'?6:count+(scenario==='question'?1:0))+' submissions ('+scenario+') with no extra requests.')
}finally{
  batch.resolve();server.closeAllConnections();server.close()
  assert.equal(dirname(realpathSync(root)),scratch)
  assert.match(basename(root),/^umi-timer-test-[A-Za-z0-9]{6}$/)
  assert.ok(!lstatSync(root).isSymbolicLink())
  await rm(root,{recursive:true,maxRetries:6,retryDelay:300})
}
