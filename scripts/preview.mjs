import {monitorPreviews} from './preview-monitor.mjs'
import {openBrowser,fixture} from '../tests/surfaces.mjs'
import {mkdirSync} from 'node:fs'
const out='.local/previews'
mkdirSync(out,{recursive:true})
const browser=await openBrowser()
try{
 for(const [name,w,h,mobile] of [['android',393,867,true],['windows',1216,810,false]]){
  const {page,faults}=await fixture(browser,w,h,mobile)
  if(mobile){
    await page.evaluate(()=>window.qa.message({kind:'controls',power:true,registered:true,remote:true,busy:false,pending:null,desktopChat:true}))
    await page.locator('.effort-selector').click()
    await page.locator('.energy-picker .continuous').click()
    await page.locator('.energy-picker .boost').click()
    await page.locator('.scrim').click({position:{x:4,y:4}})
    await page.waitForTimeout(240)
  }
  if(!mobile){
    await page.evaluate(()=>{
     const qa=window.qa
     qa.pc.paired=[{kid:'example',name:'Android mẫu',added:Date.now(),internet:true,provisioned:true,power:true,registered:true,desktopChat:true,audio:true,screenshot:false}]
     qa.pc.network.links=[{kid:'example',name:'Android mẫu',ip:'',via:'remote',rtt:49.3,series:[58,55,51,52,50,47,53,58,63,59,53,47,49,54,58,50,52,49],testing:false,count:0,measured:null}]
     qa.pc.device.name='Android mẫu'
     qa.pc.device.yogaConnected=true;qa.pc.yogaBound=true
     qa.message({...qa.pc})
    })
    await page.waitForTimeout(300)
  }
  await page.screenshot({path:out+'/'+name+'.png'})
  if(mobile){
    await page.getByRole('button',{name:'Mở thanh bên',exact:true}).click()
    await page.waitForTimeout(320)
    await page.evaluate(()=>window.qa.message({kind:'desktopActivity',threads:['thread-2']}))
    await page.waitForTimeout(160)
    await page.screenshot({path:out+'/android-drawer.png'})
    await page.evaluate(()=>window.qa.message({kind:'desktopActivity',threads:[]}))
    await page.locator('.lib-entry').first().click({button:'right'})
    await page.getByText('Tùy chọn hội thoại',{exact:true}).waitFor()
    await page.waitForTimeout(300)
    await page.screenshot({path:out+'/android-manage.png'})
    await page.getByRole('button',{name:'Ghim trên điện thoại',exact:true}).click()
    await page.getByText('Đã ghim',{exact:true}).waitFor()
    await page.locator('.thread-notice').waitFor({state:'hidden'})
    await page.screenshot({path:out+'/android-pins.png'})
    await page.locator('.drawer-foot').getByRole('button',{name:'Nguồn PC'}).click()
    await page.locator('.power-options').waitFor()
    await page.waitForTimeout(330)
    await page.screenshot({path:out+'/android-power.png'})
    await page.getByRole('button',{name:'Đóng',exact:true}).click()
    await page.getByRole('button',{name:'Mở thanh bên',exact:true}).click()
    await page.locator('.drawer-host').click()
    await page.evaluate(()=>{
      const qa=window.qa
      const sample={name:'Studio',via:'remote',kid:'example',ip:'',rtt:49.3,series:[58,55,51,52,50,47,53,58,63,59,53,47,49,54,58,50,52,49],testing:false,count:0,measured:null}
      qa.message({...qa.phone,via:'remote',mode:'remote',stats:sample,alias:'Máy nhà',
        saved:[{id:'fixture',name:'Studio',alias:'Máy nhà',mode:'remote',available:true},{id:'studio2',name:'Studio',alias:'Văn phòng',mode:'wifi',presence:{state:'online',via:'wifi'}}],
        hosts:[{id:'studio2',name:'Studio',known:true,via:'wifi',ip:'192.0.2.88'}]})
    })
    await page.waitForTimeout(290)
    await page.screenshot({path:out+'/android-connection.png'})
    await page.getByRole('button',{name:'Đổi PC',exact:true}).click()
    await page.waitForTimeout(300)
    await page.screenshot({path:out+'/android-computers.png'})
    await page.getByRole('button',{name:'Đóng',exact:true}).click()
    await page.locator('.mobile-nav').getByText('Hội thoại').click()
    await page.getByRole('button',{name:'Mở thanh bên',exact:true}).click()
  }else{
    await page.getByRole('button',{name:'Tải app Android',exact:true}).click()
    await page.getByRole('img',{name:'Mã QR tải Umi Link cho Android'}).waitFor()
    await page.waitForTimeout(320)
    await page.screenshot({path:out+'/windows-android.png'})
    await page.getByRole('button',{name:'Đóng',exact:true}).click()
    await page.locator('.nav-item').filter({hasText:'Thiết bị'}).click()
    await page.waitForTimeout(300)
    await page.screenshot({path:out+'/windows-devices.png'})
    await page.getByRole('button',{name:'Tùy chọn Internet'}).click()
    await page.waitForTimeout(300)
    await page.screenshot({path:out+'/windows-internet.png'})
    await page.getByRole('button',{name:'Đóng',exact:true}).click()
  }
  if(!mobile)await page.locator('.nav-item').filter({hasText:'Hội thoại'}).first().click()
  await page.locator('.lib-entry').first().click()
  await page.locator('.message.bot').waitFor();await page.waitForTimeout(300)
  await page.screenshot({path:out+'/'+name+'-reader.png'})
  if(mobile){
   await page.getByRole('textbox',{name:'Tin nhắn cho Codex'}).fill('Kiểm tra bản dựng mới và tổng hợp các lỗi cần xử lý trước buổi họp.')
   await page.getByRole('button',{name:'Hẹn gửi',exact:true}).click()
   await page.getByRole('button',{name:'Mai 8h',exact:true}).click()
   await page.waitForTimeout(300)
   await page.screenshot({path:out+'/android-schedule.png'})
   await page.getByRole('button',{name:'Đóng',exact:true}).click()
   await page.getByRole('textbox',{name:'Tin nhắn cho Codex'}).fill('')
   await page.evaluate(()=>window.qa.message({kind:'controls',power:true,registered:true,remote:true,busy:false,pending:null,desktopChat:false}))
   await page.evaluate(()=>{
    const send=part=>window.qa.message({kind:'part',thread:'thread-1',project:'paper',part})
    const time=Date.now()
    send({id:'mobilecheck',role:'user',text:'Kiểm tra giúp mình giao diện chat mới.',time})
    send({id:'run',role:'tool',state:'completed',text:'npm run test',label:'npm run test',kind:'command',exitCode:0,durationMs:684,time})
    send({id:'result',role:'assistant',text:'Cả 3 bài kiểm tra đều đạt. Mình đã kiểm tra thanh bên, phần chọn dự án và cách hiển thị kết quả lệnh.',time})
   })
   await page.locator('.activity-toggle').waitFor()
   await page.screenshot({path:out+'/android-activity.png'})
   await page.locator('.activity-toggle').click()
   await page.getByText('Mã thoát 0').waitFor()
   await page.waitForTimeout(300)
   await page.screenshot({path:out+'/android-command.png'})
   await page.getByRole('button',{name:'Đóng',exact:true}).click()
   await page.locator('.effort-selector').click()
   await page.waitForTimeout(300)
   // These shots use only the synthetic conversation above.
   await page.screenshot({path:out+'/android-modes.png'})
   await page.locator('.scrim').click({position:{x:4,y:4}})
   await page.evaluate(()=>{
     const qa=window.qa
     qa.message({...qa.state,pending:[{ticket:'sample-question',type:'question',source:'link',thread:'thread-1',project:'paper',
       title:qa.rows[0].title,canAccept:true,reason:'',detail:'',questions:[
        {id:'release',header:'Kế hoạch phát hành',text:'Bạn muốn gửi bản tin vào lúc nào?',secret:false,
          options:['Sáng thứ Hai','Chiều thứ Sáu'],descriptions:['Gửi trước buổi họp đầu tuần.','Gửi cùng bản tổng kết tuần.']}
       ]}]})
   })
   await page.locator('.reply-strip').waitFor()
   await page.waitForTimeout(280)
   await page.screenshot({path:out+'/android-request.png'})
   await page.locator('.reply-strip').click()
   await page.locator('.reply-option').first().click()
   await page.waitForTimeout(280)
   await page.screenshot({path:out+'/android-reply.png'})
   await page.setViewportSize({width:320,height:420})
   await page.locator('.reply-input').fill('Sau buổi họp sáng thứ Hai nhé.')
   await page.waitForTimeout(220)
   await page.screenshot({path:out+'/android-reply-compact.png'})
  }
  if(faults.length)throw Error(faults.join('\n'))
  await page.close()
 }
 {
  const {page:p,faults}=await fixture(browser,393,867,true)
  await p.evaluate(()=>window.qa.message({kind:'controls',desktopChat:true}))
  await p.getByRole('button',{name:'Mở thanh bên',exact:true}).click()
  await p.locator('.lib-entry').first().click()
  await p.locator('.message.bot').waitFor()
  await p.evaluate(()=>{
    const qa=window.qa,now=Date.now()
    qa.message({kind:'part',thread:'thread-1',project:'paper',part:{id:'gallery',role:'assistant',time:now,text:'Mình đã xuất ảnh bìa và video giới thiệu. Chạm vào từng tệp để xem.',media:[
      {name:'Anh-bia.png',kind:'image',mime:'image/png',size:1675000,key:'4'.repeat(32)},
      {name:'Gioi-thieu.mp4',kind:'video',mime:'video/mp4',size:24150000,key:'5'.repeat(32)}
    ]}})
    qa.message({kind:'quota',quota:{source:'personal',available:true,five:82,week:67,accounts:[],updated:now}})
  })
  await p.locator('.media-file.movie').waitFor()
  await p.waitForTimeout(310)
  await p.screenshot({path:out+'/android-media.png'})
  if(faults.length)throw Error(faults.join('\n'))
  await p.close()
 }
 // Mention and command examples use a synthetic project and no local files.
 {
  const {page:p,faults}=await fixture(browser,393,813)
  const click=name=>p.getByRole('button',{name,exact:true}).click()
  const snap=async name=>{await p.waitForTimeout(350);await p.screenshot({path:out+'/'+name+'.png',animations:'disabled'})}
  await p.evaluate(()=>{
   const q=window.qa,send=window.UmiAndroid.send
   q.message({...q.state,composerHints:true,desktopModes:true})
   q.message({kind:'controls',host:q.phone.selected,desktopChat:true})
   q.message({kind:'quota',quota:{source:'personal',available:true,five:82,week:67,accounts:[],updated:Date.now()}})
   q.message({kind:'alertSettings',granted:true,running:true,enabled:true,finished:true,finishGranted:true,background:true})
   const groups={
    files:[['folder','Bài viết','Bài viết/'],['file','Lịch đăng.md','Bài viết/Lịch đăng.md']],
    skills:[['skill','Soát lỗi chính tả','kiem-tra-chinh-ta'],['skill','Đọc tài liệu','doc-tai-lieu']],
    apps:[['app','Lịch','Ứng dụng Codex'],['plugin','Ghi chú','Tiện ích Codex']]
   }
   window.UmiAndroid.send=value=>{
    send(value)
    const {op,rid,project,source}=JSON.parse(value)
    if(op==='composerHints')queueMicrotask(()=>q.message({kind:'composerHints',rid,source,project,
     items:groups[source].map(([kind,label,detail],i)=>({kind,label,detail,key:kind+i,token:'@'+label}))}))
   }
  })
  await click('Mở thanh bên')
  await p.getByText('Tổng hợp ý tưởng cho tuần mới',{exact:true}).first().click()
  await p.getByText(/Mình đã rà soát/).first().waitFor()
  const field=p.getByRole('textbox',{name:'Tin nhắn cho Codex'})
  await field.fill('/')
  await p.getByRole('option',{name:/\/plan/}).waitFor()
  await snap('android-slash')
  await field.fill('Kiểm tra giúp mình @')
  await p.getByRole('option',{name:/Soát lỗi chính tả/}).waitFor()
  await p.mouse.move(2,2)
  await snap('android-mentions')
  await field.fill('')
  await p.evaluate(()=>window.qa.message({kind:'turnAlert',host:'fixture',project:'paper',thread:'thread-1'}))
  await p.getByRole('button',{name:'Xem kết quả Codex'}).waitFor()
  await snap('android-finished')
  if(faults.length)throw Error(faults.join('\n'))
  await p.close()
 }
 // Only deterministic fixtures are used for published onboarding images.
 for(const [w,h,mobile] of [[393,867,true],[1216,810,false]]){
  const {page:p,faults}=await fixture(browser,w,h,mobile)
  async function snap(name){await p.waitForTimeout(350);await p.screenshot({path:out+'/'+name+'.png'})}
  const click=name=>p.getByRole('button',{name,exact:true}).click()
  if(mobile){
   await p.evaluate(()=>{
    const q=window.qa
    q.message({...q.phone,status:'scanning',via:'',selected:'',host:'',remoteEnabled:false,remoteAvailable:false,hosts:[{id:'sample',name:'Studio',via:'wifi',known:false,pair:true,ip:'192.0.2.8'}]})
   })
   await snap('android-connect')
   await click('Mã ghép và QR')
   await p.evaluate(()=>{
    const q=window.qa
    q.message({...q.phone,status:'scanning',via:'',manual:true,invite:{code:'482059',qr:'UMILINK2|192.0.2.10|'+'ABCDE123'.repeat(8)+'|1700000000000',remaining:111010}})
   })
   await snap('android-pair')
   await p.evaluate(()=>{
    const q=window.qa
    q.message({...q.phone,status:'scanning',via:'',selected:'',host:'',remoteEnabled:false,remoteAvailable:false})
    q.message({kind:'alertSettings',enabled:true,granted:true,background:true,running:false})
    q.message({kind:'deviceStatus',android:'15',xiaomi:true,battery:true,secure:true,restricted:false,appLock:true})
   })
   await p.locator('.mobile-nav').getByText('Cài đặt').click()
   await p.evaluate(()=>{
    const now=new Date()
    window.qa.message({kind:'dataUsage',period:'sample',limitMb:1000,used:685000000,warning:false,paused:false,metered:true,resetAt:new Date(now.getFullYear(),now.getMonth()+1,1).getTime()})
   })
   await p.getByText('Dữ liệu di động',{exact:true}).click()
   await snap('android-budget')
   await click('Đóng')
   await p.getByText('Quyền và kết nối nền',{exact:true}).click()
   await snap('android-security')
   await click('Đóng')
   await click('Bộ nhớ tạm')
   await p.evaluate(()=>window.qa.message({kind:'storage',limit:24*1024*1024,bytes:2621440,total:17*1024*1024}))
   await snap('android-storage')
   await click('Đóng')
   await p.getByText('Cập nhật ứng dụng',{exact:true}).click()
  }else{
   await click('Ghép thiết bị')
   await p.evaluate(()=>{const q=window.qa;q.message({...q.pc,network:{...q.pc.network,until:Date.now()+180000}})})
   await snap('windows-pair')
   await click('Quét QR')
   await snap('windows-qr')
   await click('Đóng')
   await click('Cập nhật')
  }
  await p.evaluate(()=>window.qa.message({kind:'appUpdate',phase:'current',auto:true,canNotify:true,current:'1.17.0',latest:'1.17.0'}))
  await snap(mobile?'android-updates':'windows-updates')
  if(!mobile){
    await p.evaluate(()=>window.qa.message({kind:'appUpdate',phase:'available',auto:true,notice:true,current:'1.9.0',latest:'1.17.0',size:83000000}))
    await snap('windows-available')
  }
  if(faults.length)throw Error(faults.join('\n'))
  await p.close()
 }
 await monitorPreviews(browser,out)
 console.log('Offline preview with sample data in '+out)
}finally{await browser.close()}
