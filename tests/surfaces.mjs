import {chromium} from 'playwright'
import path from 'node:path'
import fs from 'node:fs'
import {fileURLToPath} from 'node:url'

const root=fileURLToPath(new URL('../www/',import.meta.url))
const origin='https://umi.invalid/'
export function openBrowser(){
  const paths=[process.env.UMI_BROWSER,process.env['ProgramFiles(x86)']&&path.join(process.env['ProgramFiles(x86)'],'Microsoft','Edge','Application','msedge.exe')].filter(Boolean)
  return chromium.launch({headless:true,executablePath:paths.find(f=>fs.existsSync(f))})
}
export async function fixture(b,width,height,mobile=true){
 const page=await b.newPage({viewport:{width,height},deviceScaleFactor:1,isMobile:mobile,hasTouch:mobile,locale:'vi-VN'})
 const faults=[];page.on('pageerror',e=>faults.push(e.message))
 page.setDefaultTimeout(9000)
 await page.route('**/*',route=>{
    const url=route.request().url(),file=url.slice(origin.length)||'index.html'
    if(!url.startsWith(origin)||!/^[\w.-]+\.(js|html|css|woff2|svg)$/.test(file))return route.abort()
    return route.fulfill({path:path.join(root,file)})
 })
 await page.addInitScript(({mobile})=>{
  const now=Date.now(),tasks=[],events=new EventTarget()
  const message=p=>(mobile?window:events).dispatchEvent(new MessageEvent('message',{data:mobile?JSON.stringify(p):p}))
  const phone={kind:'mobile',name:'Điện thoại mẫu',selected:'fixture',host:'Studio',status:'online',ip:'192.0.2.10',mode:'auto',via:'usb',hosts:[],saved:[],remoteAvailable:true,remoteEnabled:true,stats:null,fast:true,touchReady:false,voiceReady:true}
  const projects=[{id:'paper',name:'Bản thảo',write:false},{id:'tools',name:'Công cụ',write:false},{id:'long',name:'Tên dự án rất dài để thử bố cục trên điện thoại',write:false}]
  const state={kind:'state',status:'ready',error:'',models:[{id:'gpt-6.3-astra',name:'GPT',default:true,efforts:['low','medium','high','xhigh','max','ultra','persistent'],effort:'high',tiers:['priority'],tier:'default'},
    {id:'gpt-6.2-sol',name:'Sol',default:false,efforts:['low','medium','high','max'],effort:'low',tiers:['priority','ultrafast'],tier:'default'},
    {id:'small-local',name:'Local',default:false,efforts:['low'],effort:'low',tiers:[],tier:'default'}],active:[],pending:[],projects,library:true,revision:0}
  const pc={kind:'local',name:'Studio',version:'1.11.0',lan:true,usb:true,paused:false,minimize:true,library:true,
    remote:{internet:true,fixedHost:'',locate:true,tunnel:{phase:'ready',problem:'',directory:'synced',domain:'studio-demo.example.org',managedPort:42764}},
    desktopQuestions:true,shareQuota:true,folders:projects.map(f=>({...f,path:'D:\\Demo\\'+f.id})),recent:[],paired:[],
    network:{host:'fixture',until:0,addresses:[{ip:'192.0.2.8',name:'Ethernet'}],links:[],lanError:'',usbError:''},
    mirror:{installed:false,state:'idle',version:'5.2',via:'usb',readOnly:false,quality:'balance',wifi:''},cast:{state:'idle',message:'',width:0,height:0,control:false},
    device:{status:'ready',name:'Điện thoại mẫu',installed:true,error:''},log:[]}
  const quota={kind:'quota',quota:{available:true,source:'pool',members:8,loaded:8,five:653,week:586,speed:36.8,speedAt:now,updated:now,message:'',
    accounts:Array.from({length:8},(_,i)=>({position:i+1,five:i===0?58:85,week:i===0?61:75,at:now}))}}
  const groups=projects.map(x=>({id:x.id,name:x.name,project:x.id,pinned:false}))
  function item(title,project,n){
    return {id:'thread-'+n,project,group:project,title,updated:now-n*120000,model:'',own:n===1,pinned:false,position:1000,section:'',sectionName:''}
  }
  const rows=[item('Tổng hợp ý tưởng cho tuần mới','paper',1),item('Kiểm tra bản cập nhật','tools',2),item('Chỉnh phần mở đầu cho bản tin','paper',3),item('Lên lịch gửi bản tin','paper',4),item('Chuẩn bị bản phát hành Windows','tools',5),item('Soát lại tài liệu hướng dẫn','tools',6)]
  const handle=p=>{
    tasks.push(p)
    const send=body=>queueMicrotask(()=>message(body))
    if(p.op==='ready'){
      send(mobile?phone:pc);if(mobile)send({kind:'controls',power:true,registered:true,remote:true,busy:false,pending:null});send(state);send({kind:"alertSettings",enabled:true,granted:true,running:true});send({kind:'desktopPolicy',view:false,input:false,shareQuota:true});send(quota)
    }else if(p.op==='library'){
      const extra=!!p.cursor
      send({kind:'library',rid:p.rid,groups,sections:[{id:'pin',name:'Pinned'}],archived:p.archived,revision:state.revision,append:extra,
        rows:p.archived?(extra?[{...item('Tin từ trang sau','paper',5),archived:true}]:[{...item('Lưu trữ trước đó','tools',4),archived:true}]):rows,
        cursor:p.archived&&!extra?'older':''})
    }else if(p.op==='read'){
      send({kind:'history',rid:p.rid,project:p.project,thread:p.thread,rows:[
        {role:'user',id:'user',text:'Xem giúp mình kế hoạch tuần mới còn thiếu gì nhé.',time:now-65000},
        {role:'assistant',id:'text',text:'Mình đã rà soát **bản thảo cho tuần mới**.\n\n- Lịch đăng đã đủ từ thứ Hai đến thứ Sáu.\n- Hai bài còn thiếu ảnh minh họa.\n\nMình đã đánh dấu hai bài đó trong bảng kế hoạch để bạn xem lại.',time:now}],
        cursor:'',own:p.thread==='thread-1',append:false,cut:false,mark:'example'})
    }else if(p.op==='commandDetail'){
      send({kind:'commandDetail',rid:p.rid,thread:p.thread,project:p.project,item:p.item,detail:{command:'npm run test',output:'✓  Tải hội thoại        18 ms\n✓  Mở dự án              9 ms\n✓  Hiện kết quả         31 ms\n\n3 bài kiểm tra đã đạt',exitCode:0,durationMs:684,state:'completed',folder:'D:\\Demo\\web'}})
    }else if(p.op==='voice')send({kind:'dictated',rid:p.rid,text:'Xem lại giúp mình những gì đã thay đổi'})

  }
  window.qa={message,phone,pc,state,tasks,rows}
  if(mobile)window.UmiAndroid={send:s=>handle(JSON.parse(s))}
  else {
   // Headless Shell omits the namespace that Edge provides to WebView2.
   window.chrome??={}
   Object.defineProperty(window.chrome,'webview',{value:Object.assign(events,{postMessage:handle})})
  }
 },{mobile})
 await page.goto(origin);await page.waitForSelector(mobile?'.phone-chat .composer':'.desktop .hero')
 await page.evaluate(()=>document.fonts.ready)
 return {page,faults}
}
