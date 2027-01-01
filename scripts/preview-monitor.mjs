import {fixture,openBrowser} from '../tests/surfaces.mjs'
import {mkdirSync} from 'node:fs'
import {fileURLToPath} from 'node:url'
import path from 'node:path'

// Static documentation only. The native app never supplies this data.
export async function monitorPreviews(browser,out){
  const {page:p,faults}=await fixture(browser,1176,788,false)
  const snap=async(page,name)=>{await page.waitForTimeout(260);await page.screenshot({path:out+'/'+name+'.png',animations:'disabled'})}
  await p.evaluate(()=>{
    const q=window.qa
    q.pc.paired=[{kid:'example',name:'Điện thoại cá nhân',internet:false,registered:false,provisioned:false,power:false}]
    q.pc.network.links=[{kid:'example',name:'Điện thoại cá nhân',via:'wifi',boundInternet:true,ip:'',rtt:3.2,series:[4,5,4,2,3,5,3],testing:false,count:0,measured:null}]
    q.pc.remote={internet:false,fixedHost:'',locate:true,tunnel:{phase:'off',problem:'',directory:'off',domain:''}}
    q.message(structuredClone(q.pc))
  })
  await p.getByRole('button',{name:'Dùng Internet',exact:true}).click()
  const guide=p.getByRole('dialog',{name:'Dùng Internet'})
  await guide.getByRole('button',{name:'Bật Internet cho máy này'}).waitFor()
  await guide.screenshot({path:out+'/windows-remote-guide.png',animations:'disabled'})
  await p.evaluate(()=>{
    const q=window.qa
    Object.assign(q.pc.paired[0],{internet:true,provisioned:true})
    q.pc.remote={internet:true,fixedHost:'',locate:true,tunnel:{phase:'ready',problem:'',directory:'synced',domain:''}}
    q.message(structuredClone(q.pc))
  })
  await guide.getByText('Đường truyền đã xác minh',{exact:true}).waitFor()
  await guide.screenshot({path:out+'/windows-remote-ready.png',animations:'disabled'})
  await p.keyboard.press('Escape')
  await p.getByText('Giao diện Theo dõi',{exact:true}).click()
  await snap(p,'windows-monitor')
  if(faults.length)throw Error(faults.join('\n'))
  await p.close()

  const {page, faults:errors}=await fixture(browser,393,850)
  await page.clock.install({time:new Date('2026-12-29T10:22:00+07:00')})
  await page.evaluate(()=>{
    const q=window.qa
    q.message({...q.phone,stats:{rtt:3.74,via:'usb',series:[]}})
    q.message({kind:'controls',monitor:{scope:'example',metrics:true,audio:true,screenshot:true,music:true,musicLocal:true}})
    const send=window.UmiAndroid.send
    let i=0
    window.UmiAndroid.send=json=>{
      send(json);const m=JSON.parse(json)
      if(m.op==='monitorDisplay'&&m.full)queueMicrotask(()=>q.message({kind:'phoneBattery',scope:m.scope,level:82,charging:false}))
      if(m.op!=='monitorRead')return
      i++
      if(m.music)queueMicrotask(()=>q.message({kind:'monitorMusic',host:'fixture',scope:m.scope,rid:m.rid,
        music:{state:'playing',title:'Phía bên kia đồi',artist:'Umi Studio',position:22+i*4,duration:207}}))
      queueMicrotask(()=>q.message({kind:'monitorSample',host:'fixture',scope:m.scope,rid:m.rid,shotTicket:'demo',
        vitals:{cpu:Math.round(34+11*Math.sin(.42*i)+8*Math.sin(i*1.47)+(i%17===0?17:0)),memory:32768,available:12708+Math.round(622*Math.sin(i*.17)),drive:489000,free:161792,up:612000,down:5800000,battery:null,mains:true,uptime:22800+i},
        audio:{speaker:false,mic:true,volume:65,ticket:'example'}}))
    }
  })
  await page.getByRole('button',{name:'Mở thanh bên'}).click()
  await page.getByRole('button',{name:'Theo dõi PC',exact:true}).click()
  await page.locator('.desk-switches').waitFor()
  await page.clock.runFor(61000)
  await snap(page,'android-monitor')
  const button=name=>page.getByRole('button',{name,exact:true})
  await button('Cài đặt Theo dõi PC').click()
  await snap(page,'android-monitor-settings')
  await button('Sắp xếp tiện ích').click()
  await page.locator('.arranging').waitFor()
  await snap(page,'android-monitor-grid')
  await button('Hủy chỉnh sửa').click()
  await page.getByRole('button',{name:'Toàn màn hình',exact:true}).click()
  await page.setViewportSize({width:874,height:393})
  await snap(page,'android-monitor-wide')
  for(const [layout,base,primary,secondary,music] of [
    ['wave','#061D29','#41CFFF','#75EFC8','Cột nhịp'],['led','#171509','#FFD46B','#DAFF89','Băng cassette'],
    ['type','#F1F6FC','#087665','#6944C0','Chữ lớn'],['clock','#26131F','#FFAE82','#FC88B7','Đĩa than']
  ]){
    await page.evaluate(design=>window.qa.message({kind:'controls',monitor:{scope:'example',metrics:true,audio:true,screenshot:true,music:true,musicLocal:true,design}}),{layout,base,primary,secondary})
    await button('Cài đặt Theo dõi PC').click()
    await button(music).click()
    await page.getByRole('dialog',{name:'Theo dõi PC'}).getByRole('button',{name:'Đóng',exact:true}).click()
    await page.locator('.face-'+layout).waitFor()
    await snap(page,'android-monitor-'+layout)
  }
  if(errors.length)throw Error(errors.join('\n'))
  await page.close()
}
if(fileURLToPath(import.meta.url)===path.resolve(process.argv[1])){
 const out='.local/previews'
 mkdirSync(out,{recursive:true})
 const browser=await openBrowser()
 try{await monitorPreviews(browser,out)}finally{await browser.close()}
}
