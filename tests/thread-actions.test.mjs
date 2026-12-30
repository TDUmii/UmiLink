import {after,before,test} from 'node:test'
import assert from 'node:assert/strict'
import {fixture,openBrowser} from './surfaces.mjs'

let browser
before(async()=>{browser=await openBrowser()})
after(async()=>await browser?.close())
const button=(p,name)=>p.getByRole('button',{name,exact:true})
const actions=p=>p.evaluate(()=>window.qa.tasks.filter(t=>t.op==='manageThreads'))
const theRow=(p,text)=>p.locator('.lib-entry').filter({hasText:text}).first()
async function hold(p,element){
 const c=await p.context().newCDPSession(p)
 try{
  await element.scrollIntoViewIfNeeded();await p.waitForTimeout(280)
  const box=await element.boundingBox()
  await c.send('Input.dispatchTouchEvent',{type:'touchStart',touchPoints:[{x:box.x+box.width/2,y:box.y+box.height/2}]})
  await p.waitForTimeout(570)
  await c.send('Input.dispatchTouchEvent',{type:'touchEnd',touchPoints:[]})
  await p.locator('.thread-menu').waitFor()
 }finally{await c.detach()}
}
async function open(t,width=393,height=750){
 const {page:p,faults}=await fixture(browser,width,height)
 t.after(async()=>{await p.close();assert.deepEqual(faults,[])})
 await p.evaluate(()=>{
  const qa=window.qa
  qa.message({kind:'controls',desktopChat:true})
  qa.archived=[{...qa.rows[2],id:'old-1',title:'Bản lưu mùa hạ',archived:true},{...qa.rows[3],id:'old-2',title:'Bản lưu mùa thu',archived:true}]
  qa.live=qa.rows.map(t=>({...t,archived:false}))
  qa.reply=x=>queueMicrotask(()=>qa.message(x))
  const send=window.UmiAndroid.send
  window.UmiAndroid.send=raw=>{
    const x=JSON.parse(raw)
    if(x.op==='manageThreads'){
      qa.tasks.push(x);const results=[]
      for(const selected of x.items){
        const {thread,project}=selected
        if(qa.fail===thread){results.push({thread,project,error:'Đang xử lý hoặc có tin chờ gửi.'});continue}
        const item=[...qa.live,...qa.archived].find(i=>i.id===thread)
        qa.live=qa.live.filter(i=>i.id!==thread);qa.archived=qa.archived.filter(i=>i.id!==thread)
        if(x.action==='archive')qa.archived.unshift({...item,archived:true})
        if(x.action==='unarchive')qa.live.unshift({...item,archived:false})
        results.push({thread,project,error:''})
        qa.reply({kind:'threadChanged',thread,project,action:x.action})
      }
      qa.reply({kind:'threadResult',rid:x.rid,action:x.action,results});return
    }
    if(x.op!=='library')return send(raw)
    qa.tasks.push(x)
    qa.reply({kind:'library',rid:x.rid,archived:x.archived,rows:x.archived?qa.archived:qa.live,revision:0,cursor:'',sections:[],groups:qa.state.projects.map(f=>({...f,project:f.id}))})
  }
 })
 await button(p,'Mở thanh bên').click();await button(p,'Gần đây').click()
 await theRow(p,'Kiểm tra bản cập nhật').waitFor()
 return p
}
for(const w of [320,393])test('Long press, select across projects, archive, restore and confirm permanent delete at '+w,async t=>{
 const p=await open(t,w,w===320?567:815)
 await hold(p,theRow(p,'Kiểm tra bản cập nhật'))
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(x=>x.op==='read').length),0)
 await button(p,'Chọn nhiều').click()
 await theRow(p,'Tổng hợp ý tưởng').tap()
 await p.getByText('Đã chọn 2',{exact:true}).waitFor()
 assert.ok(await p.locator('.thread-selection').evaluate(e=>e.scrollWidth<=e.clientWidth+1))
 await p.locator('.selection-actions').getByText('Lưu trữ',{exact:true}).click()
 await p.waitForFunction(()=>window.qa.archived.length===4)
 const tx=await actions(p)
 assert.equal(tx.length,1);assert.equal(tx[0].action,'archive')
 assert.deepEqual(tx[0].items.map(t=>t.project).sort(),['paper','tools'])
 assert.ok(tx[0].items.every(t=>!t.archived&&!('title' in t)&&t.updated>0))
 await button(p,'Lưu trữ').click()
 await hold(p,theRow(p,'Bản lưu mùa thu'))
 await button(p,'Khôi phục').click()
 await p.waitForFunction(()=>window.qa.archived.length===3)
 await hold(p,theRow(p,'Bản lưu mùa hạ'))
 await button(p,'Chọn nhiều').click()
 await theRow(p,'Kiểm tra bản cập nhật').tap()
 await p.locator('.selection-actions').getByText('Xóa',{exact:true}).click()
 await button(p,'Hủy').click()
 assert.equal((await actions(p)).length,2)
 await button(p,'Xóa').click()
 assert.equal(await p.locator('.thread-targets li').count(),2)
 await button(p,'Xóa 2 hội thoại').click()
 await p.waitForFunction(()=>window.qa.archived.length===1)
 const del=(await actions(p)).at(-1)
 assert.ok(del.confirmed&&del.count===2&&del.items.every(x=>x.archived))
 assert.equal(del.action,'delete')
})
test('An archived read-only thread can be restored and a live chat can be deleted without a branch',async t=>{
 const p=await open(t)
 await button(p,'Lưu trữ').click()
 await theRow(p,'Bản lưu mùa hạ').click()
 await p.locator('.archived-note').waitFor()
 await button(p,'Mở thanh bên').click();await hold(p,theRow(p,'Bản lưu mùa hạ'))
 await button(p,'Khôi phục').click()
 await p.waitForFunction(()=>window.qa.live.length===7)
 await button(p,'Gần đây').click()
 await hold(p,theRow(p,'Bản lưu mùa hạ'));await button(p,'Xóa hội thoại').click()
 await button(p,'Xóa 1 hội thoại').click()
 await p.waitForFunction(()=>window.qa.live.length===6)
 await button(p,'Đóng danh sách').click()
 await p.locator('.welcome').waitFor()
 assert.equal(await p.evaluate(()=>window.qa.tasks.some(t=>t.op==='send'||t.op==='steer')),false)
 assert.ok(!(await actions(p)).at(-1).items[0].archived)
})
test('Busy spinners, failed subset, selection back and revoked desktop rights',async t=>{
 const p=await open(t)
 await p.evaluate(()=>{window.qa.fail='thread-1';window.qa.message({kind:'desktopActivity',threads:['thread-1']})})
 await theRow(p,'Tổng hợp ý tưởng').locator('.spin').waitFor()
 await hold(p,theRow(p,'Tổng hợp ý tưởng'));await p.locator('.thread-busy').waitFor()
 assert.equal(await button(p,'Xóa hội thoại').count(),0)
 await button(p,'Chọn nhiều').click()
 await p.evaluate(()=>window.qa.message({kind:'back'}))
 await p.locator('.thread-selection').waitFor({state:'hidden'})
 await hold(p,theRow(p,'Kiểm tra bản cập nhật'));await button(p,'Chọn nhiều').click()
 await theRow(p,'Tổng hợp ý tưởng').click()
 await p.locator('.selection-actions').getByText('Lưu trữ',{exact:true}).click()
 await p.getByText('Đã xử lý 1 / 2',{exact:true}).waitFor()
 await button(p,'Đóng kết quả').click()
 await p.evaluate(()=>window.qa.message({kind:'controls',desktopChat:false}))
 await hold(p,theRow(p,'Tổng hợp ý tưởng'))
 await p.locator('.thread-menu').getByText('Toàn quyền Codex').waitFor()
 assert.equal(await button(p,'Chọn nhiều').count(),0)
 assert.equal((await actions(p)).length,1)
})
test('Steering a running Desktop thread sends immediately on the same ID and reports the exact outcome',async t=>{
 const p=await open(t)
 await p.evaluate(()=>window.qa.message({kind:'desktopActivity',threads:['thread-2']}))
 await theRow(p,'Kiểm tra bản cập nhật').click()
 await p.locator('.message.bot').waitFor()
 const editor=p.getByRole('textbox',{name:'Tin nhắn cho Codex'})
 await editor.fill('Thêm chế độ sáng')
 await button(p,'Bổ sung yêu cầu').click()
 const sent=await p.evaluate(()=>window.qa.tasks.filter(t=>t.op==='steer'))
 assert.equal(sent.length,1);assert.equal(sent[0].thread,'thread-2');assert.ok(sent[0].followUp&&sent[0].desktop)
 await p.evaluate(x=>window.qa.message({...x,kind:'accepted',steering:true,queued:false}),sent[0])
 await p.getByText('Đang bổ sung vào lượt này…').waitFor()
 assert.ok(await editor.isEnabled())
 await p.evaluate(x=>window.qa.message({...x,kind:'steerResult',result:'steered'}),sent[0])
 await p.getByText('Đã bổ sung vào lượt đang chạy').waitFor()
 assert.equal(await p.locator('.desktop-queue').count(),0)
 await p.evaluate(()=>window.qa.message({kind:'desktopActivity',threads:[]}))
 await button(p,'Gửi tin nhắn').waitFor()
})

test('One chat waiting on a question keeps messages separate from answers in the phone composer',async t=>{
 const p=await open(t,340,670)
 await theRow(p,'Kiểm tra bản cập nhật').click()
 await p.locator('.message.bot').waitFor()
 await p.evaluate(()=>{
  const q=window.qa
  q.card={thread:'thread-2',project:'tools',source:'desktop',type:'question',ticket:'desk-test-2',canAccept:true,
    questions:[{id:'reply',text:'Bạn muốn ưu tiên gì?',options:['A','B'],secret:false}]}
  q.message({...q.state,desktopActive:['thread-2'],pending:[q.card]})
 })
 await p.locator('.reply-strip').waitFor()
 const editor=p.getByRole('textbox',{name:'Tin nhắn cho Codex'})
 await editor.fill('Yêu cầu bổ sung cho công việc hiện tại')
 await button(p,'Bổ sung yêu cầu').click()
 const req=await p.evaluate(()=>window.qa.tasks.find(t=>t.op==='steer'))
 assert.equal(req.thread,'thread-2');assert.ok(req.followUp&&req.queueIfBusy&&req.desktop)
 await p.evaluate(r=>window.qa.message({...r,kind:'accepted',steering:true,queued:false}),req)
 await p.evaluate(r=>window.qa.message({...r,kind:'steerResult',result:'queued'}),req)
 await p.getByText('Tin nhắn không thay cho câu trả lời.',{exact:true}).waitFor()
 await p.getByText('1 tin chờ · Còn câu hỏi chưa trả lời',{exact:true}).waitFor()
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(t=>t.op==='decision').length),0)
 await p.locator('.reply-strip').click()
 await p.getByRole('dialog',{name:'Trả lời Codex'}).getByText('Bạn muốn ưu tiên gì?',{exact:true}).waitFor()
 assert.equal(await button(p,'Gửi trả lời').isEnabled(),false)
})
test('The phone confirms one existing queue item without sending another copy or answering a question',async t=>{
 const p=await open(t,320,640)
 await p.evaluate(()=>{
  const q=window.qa
  q.head={client:'12345678-1234-1234-1234-123456789abc',text:'Sửa phần thứ hai trong bản nháp',canSteer:true}
  q.message({...q.state,desktopActive:['thread-2'],pending:[{thread:'thread-2',project:'tools',source:'desktop',type:'question',
    ticket:'desk-1',canAccept:true,questions:[{id:'reply',text:'Chọn màu nào?',options:['Xanh','Tím'],secret:false}]}]})
  const prior=window.UmiAndroid.send
  window.UmiAndroid.send=raw=>{
    const req=JSON.parse(raw)
    if(req.op!=='read')return prior(raw)
    q.tasks.push(req)
    q.latest=req
    queueMicrotask(()=>q.message({kind:'history',thread:req.thread,project:req.project,rid:req.rid,
      rows:[{id:'one',role:'assistant',text:'Đang làm',time:Date.now()}],queue:[q.head],mark:'qa',cursor:'',append:false}))
  }
 })
 await theRow(p,'Kiểm tra bản cập nhật').click()
 const actions=()=>p.evaluate(()=>window.qa.tasks.filter(t=>['send','steer','decision','steerQueued'].includes(t.op)))
 await button(p,'Chuyển hướng').click()
 const sheet=p.getByRole('dialog',{name:'Chuyển hướng tin đang chờ?'})
 await sheet.getByText(/Cửa sổ Codex có thể hiện lên/).waitFor()
 await sheet.getByText(/Câu hỏi vẫn mở/).waitFor()
 assert.equal((await actions()).length,0)
 await p.evaluate(()=>{
   const q=window.qa
   q.message({kind:'unchanged',thread:q.latest.thread,project:q.latest.project,rid:q.latest.rid,queue:[{...q.head,client:'replaced'}]})
 })
 await sheet.getByText(/Tin đầu hàng đợi đã thay đổi/).waitFor()
 assert.equal(await button(p,'Chuyển hướng ngay').count(),0)
 await sheet.locator('.sheet-buttons button').first().click()
 await p.evaluate(()=>{
   const q=window.qa
   q.message({kind:'unchanged',thread:q.latest.thread,project:q.latest.project,rid:q.latest.rid,queue:[q.head]})
 })
 await button(p,'Chuyển hướng').click()
 await button(p,'Chuyển hướng ngay').click()
 const list=await actions();assert.equal(list.length,1)
 const req=list[0]
 assert.equal(req.op,'steerQueued');assert.ok(req.confirmed)
 assert.equal(req.client,'12345678-1234-1234-1234-123456789abc')
 assert.equal(req.thread,'thread-2');assert.ok(!('text' in req||'answers' in req))
 await p.evaluate(x=>window.qa.message({...x,kind:'queuedSteerResult',result:'queued'}),req)
 await p.getByText(/Tin vẫn chờ. Codex cần hiện đúng chat/).waitFor()
 assert.equal((await actions()).length,1)
 assert.equal(await p.locator('.reply-strip').count(),1)
 assert.ok(await p.locator('.desktop-queue').evaluate(node=>node.scrollWidth<=node.clientWidth+1))
})

test('Basic phone pins persist per PC, retain native Codex pins and contain no titles',async t=>{
 const p=await open(t,320,615)
 await p.evaluate(()=>{window.qa.message({kind:'controls',desktopChat:false});window.qa.live[0].pinned=true})
 await hold(p,theRow(p,'Kiểm tra bản cập nhật'))
 await button(p,'Ghim trên điện thoại').tap()
 assert.equal((await actions(p)).length,0)
 assert.deepEqual(await p.evaluate(()=>JSON.parse(localStorage.getItem('umi:thread-pins:1:fixture'))),['thread-2'])
 await button(p,'Dự án').tap()
 const section=p.locator('.lib-group').filter({has:p.locator('.lib-toggle b').getByText('Đã ghim',{exact:true})})
 await section.getByText('Kiểm tra bản cập nhật',{exact:true}).waitFor()
 await button(p,'Làm mới thanh bên').tap()
 await p.getByText('Ghim từ Codex',{exact:true}).waitFor()
 await section.getByText('Kiểm tra bản cập nhật',{exact:true}).tap()
 await p.locator('.composer').waitFor()
 await p.evaluate(()=>{const q=window.qa;q.message({...q.phone,selected:'second'});q.message(q.state)})
 await button(p,'Mở thanh bên').tap()
 await theRow(p,'Tổng hợp ý tưởng').waitFor()
 assert.equal(await section.count(),0)
 await p.reload()
 await button(p,'Mở thanh bên').tap()
 await section.getByText('Kiểm tra bản cập nhật',{exact:true}).waitFor()
 await hold(p,section.locator('.lib-entry').first())
 await button(p,'Bỏ ghim').tap()
 assert.equal(await p.evaluate(()=>localStorage.getItem('umi:thread-pins:1:fixture')),null)
 assert.equal(await section.count(),0)
})
test('Multiple phone pins fit a narrow screen, survive a failed archive and clear on a successful archive',async t=>{
 const p=await open(t,320,568)
 await hold(p,theRow(p,'Kiểm tra bản cập nhật'))
 await button(p,'Chọn nhiều').tap()
 await theRow(p,'Tổng hợp ý tưởng').tap()
 assert.ok(await p.locator('.selection-actions').evaluate(e=>e.scrollWidth<=e.clientWidth+1))
 await button(p,'Ghim').tap()
 const ids=()=>p.evaluate(()=>JSON.parse(localStorage.getItem('umi:thread-pins:1:fixture')))
 assert.deepEqual(await ids(),['thread-2','thread-1'])
 await p.evaluate(()=>{window.qa.fail='thread-2'})
 await hold(p,theRow(p,'Kiểm tra bản cập nhật'));await button(p,'Chọn nhiều').tap()
 await theRow(p,'Tổng hợp ý tưởng').tap()
 await p.locator('.selection-actions').getByText('Lưu trữ',{exact:true}).tap()
 await button(p,'Đóng kết quả').waitFor()
 assert.deepEqual(await ids(),['thread-2'])
})

async function withReceipts(p){
 await p.evaluate(()=>{
  const qa=window.qa,original=window.UmiAndroid.send
  qa.jobs=[]
  qa.archived=Array.from({length:50},(_,n)=>({...qa.rows[2],id:'check-'+n,title:'Hồ sơ riêng số '+(n+1),archived:true}))
  qa.updateJob=(overrides,rid)=>{
    const now=Date.now(), job={id:qa.operation,action:'delete',phase:'running',total:50,finished:0,success:0,problems:[],uncertain:0,
      complete:false,seen:false,created:now,changed:now,sequence:1,reason:'',...overrides}
    qa.jobs=[job];qa.reply({kind:'threadJob',rid:rid||qa.operation,host:qa.phone.selected,job})
  }
  window.UmiAndroid.send=raw=>{
    const x=JSON.parse(raw)
    if(x.op==='manageThreads'){qa.tasks.push(x);qa.operation=x.rid;return}
    if(x.op==='threadJobs'){
      qa.tasks.push(x)
      if(x.action==='list')qa.reply({kind:'threadJobs',rid:x.rid,host:qa.phone.selected,jobs:qa.jobs})
      return
    }
    original(raw)
  }
  qa.state.threadJobs=true;qa.state.desktopModes=true
  qa.message(qa.state)
  qa.message({kind:'alertSettings',jobs:true,granted:true,running:true,enabled:true})
 })
 await p.waitForFunction(()=>window.qa.tasks.some(x=>x.op==='threadJobs'&&x.action==='list'))
}
test('Fifty archived chats run in the background, reconcile only via reads and never block the composer',async t=>{
 const p=await open(t,320,620);await withReceipts(p)
 await button(p,'Lưu trữ').click();await hold(p,theRow(p,'Hồ sơ riêng số 1'))
 await button(p,'Chọn nhiều').click();await button(p,'Chọn tất cả').click()
 await button(p,'Xóa').click()
 assert.equal(await p.locator('.thread-targets li').count(),50)
 assert.ok(await p.locator('.thread-targets').evaluate(el=>el.scrollHeight>el.clientHeight*2))
 await p.getByRole('switch',{name:'Báo khi xóa xong'}).waitFor()
 await button(p,'Xóa 50 hội thoại').click()
 const tx=(await actions(p))[0]
 assert.equal(tx.count,50);assert.ok(tx.background&&tx.alert&&tx.confirmed);assert.ok(tx.items.every(x=>x.archived&&!x.title))
 assert.equal(await p.locator('.thread-progress,.thread-menu').count(),0)
 await p.evaluate(()=>window.qa.updateJob({finished:7,success:7,sequence:8}))
 await p.locator('.batch-shortcut').filter({hasText:'7/50'}).waitFor()
 await button(p,'Đóng danh sách').click()
 const box=p.getByRole('textbox',{name:'Tin nhắn cho Codex'})
 await box.fill('Tôi vẫn soạn được tin khi PC đang chạy')
 await p.evaluate(()=>{
    window.qa.updateJob({phase:'done',complete:true,finished:50,success:49,sequence:51,uncertain:1,
     problems:[{index:6,title:'Hồ sơ riêng số 7',code:'verify',error:'Chờ xác nhận.'}]})
 })
 await p.locator('.batch-toast').filter({hasText:'49/50'}).waitFor()
 assert.equal(await box.inputValue(),'Tôi vẫn soạn được tin khi PC đang chạy')
 await p.locator('.batch-toast button').first().click()
 await p.getByText('Chờ xác nhận.').waitFor()
 await button(p,'Kiểm tra lại kết quả').click()
 const verify=await p.evaluate(()=>window.qa.tasks.find(x=>x.op==='threadJobs'&&x.action==='verify'))
 assert.equal(verify.job,tx.rid)
 await p.evaluate(rid=>window.qa.updateJob({phase:'done',complete:true,finished:50,success:50,sequence:53,seen:true},rid),verify.rid)
 await p.locator('.batch-count').getByText('Thành công 50').waitFor()
 await p.evaluate(()=>window.qa.updateJob({sequence:31,finished:30,success:30}))
 assert.ok((await p.locator('.batch-head').innerText()).includes('Đã xóa 50 hội thoại'))
 assert.equal((await actions(p)).length,1)
 assert.equal(await p.evaluate(()=>Object.values(localStorage).some(v=>v.includes('Hồ sơ riêng số'))),false)
})
test('Background receipt survives reconnect, rejects other hosts, stop requires confirmation, revoked access hides history',async t=>{
 const p=await open(t);await withReceipts(p)
 await p.evaluate(()=>{
    const q=window.qa;q.operation=crypto.randomUUID();q.updateJob({sequence:3,finished:2,success:2})
 })
 await button(p,'Tác vụ nền').click()
 await button(p,'Dừng phần còn lại').click()
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(t=>t.action==='stop').length),0)
 await button(p,'Xác nhận dừng phần còn lại').click()
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(t=>t.action==='stop').length),1)
 await p.evaluate(()=>window.qa.message({...window.qa.phone,status:'reconnecting'}))
 await p.locator('.batch-list').waitFor({state:'hidden'})
 await p.evaluate(()=>{
    const q=window.qa
    q.jobs[0]={...q.jobs[0],phase:'stopped',reason:'user',complete:true,sequence:4}
    q.message(q.phone);q.message({kind:'controls',desktopChat:true});q.message(q.state)
 })
 await p.locator('.batch-toast').filter({hasText:'Đã dừng'}).waitFor()
 await p.evaluate(()=>window.qa.message({kind:'focusJobs',host:'another',job:window.qa.operation}))
 assert.equal(await p.locator('.batch-list').count(),0)
 await p.evaluate(()=>window.qa.message({kind:'focusJobs',host:'fixture',job:window.qa.operation}))
 await p.getByText('Chưa xử lý 48').waitFor()
 await p.evaluate(()=>window.qa.message({kind:'controls',desktopChat:false}))
 await p.locator('.batch-list').waitFor({state:'hidden'})
 assert.equal((await actions(p)).length,0)
})
test('Active PC chat uses an explicit mode request and separates queued and steered acknowledgements',async t=>{
 const p=await open(t,360,728);await withReceipts(p)
 await p.evaluate(()=>window.qa.message({kind:'desktopActivity',threads:['thread-2']}))
 await theRow(p,'Kiểm tra bản cập nhật').click()
 await p.locator('.message.bot').waitFor()
 await p.locator('.effort-selector').click()
 await button(p,'Liên tục').click();await button(p,'Fast').click()
 await p.locator('.scrim').click({position:{x:5,y:9}})
 const tx=await p.evaluate(()=>window.qa.tasks.find(x=>x.op==='desktopMode'))
 assert.ok(tx.changeEffort&&tx.changeSpeed);assert.equal(tx.thread,'thread-2');assert.equal(tx.effort,'persistent');assert.equal(tx.serviceTier,'priority')
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(t=>['send','steer'].includes(t.op)).length),0)
 await p.evaluate(x=>window.qa.message({...x,kind:'desktopModeResult'}),tx)
 await button(p,'Mức suy luận · Liên tục').waitFor()
 await button(p,'Tốc độ Codex · Fast').waitFor()
 const box=p.getByRole('textbox',{name:'Tin nhắn cho Codex'})
 await box.fill('Gửi ngay khi đang làm')
 await button(p,'Bổ sung yêu cầu').click()
 const sent=await p.evaluate(()=>window.qa.tasks.find(x=>x.op==='steer'))
 assert.equal(sent.thread,'thread-2');assert.ok(sent.followUp&&sent.desktop&&sent.queueIfBusy);assert.ok(!sent.fork)
 await p.evaluate(x=>window.qa.message({...x,kind:'accepted',steering:true,queued:false}),sent)
 await box.fill('Bổ sung tiếp')
 await p.evaluate(x=>window.qa.message({...x,kind:'steerResult',result:'queued'}),sent)
 await p.getByText('Tin đang chờ trong đúng hội thoại trên PC').waitFor()
 assert.equal(await box.inputValue(),'Bổ sung tiếp')
 assert.equal(await p.getByText('Đã bổ sung vào lượt đang chạy').count(),0)
 await button(p,'Bổ sung yêu cầu').click()
 const all=await p.evaluate(()=>window.qa.tasks.filter(x=>x.op==='steer'))
 assert.equal(all.length,2);assert.notEqual(all[0].rid,all[1].rid)
 assert.ok(all.every(x=>x.thread==='thread-2'&&x.queueIfBusy&&!x.fork))
})
