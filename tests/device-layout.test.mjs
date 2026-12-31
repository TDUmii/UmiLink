import {before,after,test} from 'node:test'
import assert from 'node:assert/strict'
import {fixture,openBrowser} from './surfaces.mjs'

let browser
before(async()=>{browser=await openBrowser()})
after(async()=>await browser?.close())
async function devices(t,width,held=false){
 const {page:p,faults}=await fixture(browser,width,790,false)
 t.after(async()=>{await p.close();assert.deepEqual(faults,[])})
 await p.evaluate(held=>{
   const q=window.qa
   q.pc.paired=['Điện thoại cá nhân','Máy dùng tại lớp có tên rất dài để kiểm tra hiển thị trên Windows'].map((name,i)=>({
     name,kid:'example'+i,added:Date.now(),registered:true,power:true,terminal:true,desktopChat:true,
     screen:true,audio:true,internet:true,provisioned:!(held&&i),screenshot:!held||!i,held:held&&i?['screenshot']:[]
   }))
   q.pc.network.links=q.pc.paired.map((d,i)=>({name:d.name,kid:d.kid,via:i?'usb':'wifi',terminal:true,rtt:3,series:[2,3,4],ip:'',testing:false}))
   q.message(q.pc)
 },held)
 await p.locator('.nav-item').filter({hasText:'Thiết bị'}).click()
 await p.locator('.device-rights').first().waitFor()
 return p
}
for(const width of [850,1024,1190,1280,1440])test('Device controls align across rows and phones at '+width,async t=>{
 const p=await devices(t,width,true)
 for(const theme of ['dark','light']){
   await p.locator('.app').evaluate((e,light)=>e.classList.toggle('light',light),theme==='light')
   const groups=await p.locator('.trusted-device').evaluateAll(cards=>cards.map(card=>{
     const grid=card.querySelector('.device-rights'),rows=[...grid.children],box=grid.getBoundingClientRect()
     const rect=e=>{const b=e.getBoundingClientRect();return {x:b.x,y:b.y,w:b.width,h:b.height,right:b.right}}
     const switches=[...grid.querySelectorAll('[role=switch]')]
     return {width:box.width,columns:getComputedStyle(grid).gridTemplateColumns.split(' ').length,
       switches:switches.map(rect),cells:rows.map(rect),badge:rect(card.querySelector('.power-ready')),
       title:rect(card.querySelector('.trusted-name>span')),header:rect(card.querySelector('.row')),
       clipped:rows.some(e=>e.scrollWidth>e.clientWidth+1||e.scrollHeight>e.clientHeight+1||
          e.querySelector('span').scrollWidth>e.querySelector('span').clientWidth+1),overflow:card.scrollWidth>card.clientWidth+1}
   }))
   assert.equal(groups.length,2)
   for(const g of groups){
     assert.equal(g.cells.length,5);assert.equal(g.switches.length,5)
     assert.equal(g.columns,g.width>=790?5:2)
     assert.equal(g.clipped,false);assert.equal(g.overflow,false)
     assert.ok(g.badge.y<g.header.y+g.header.h&&Math.abs(g.badge.y+g.badge.h/2-g.title.y-g.title.h/2)<1)
     for(let i=0;i<5;i++){
       const cell=g.cells[i],sw=g.switches[i],wide=g.columns===5
       const column=wide?i:i===0?0:1+(i-1)%2
       assert.ok(Math.abs(cell.h-g.cells[0].h)<1)
       assert.ok(Math.abs(cell.x-g.cells[column].x)<1)
       assert.ok(Math.abs(sw.right-g.switches[column].right)<1)
       assert.ok(Math.abs(sw.x-groups[0].switches[i].x)<1)
       assert.ok(Math.abs(sw.y-cell.y-(g.switches[0].y-g.cells[0].y))<1)
       if(!wide&&i>0)assert.ok(Math.abs(cell.w-g.cells[1].w)<1)
     }
   }
 }
})
test('Legacy paired-device flags cannot expose Terminal or remote screen controls',async t=>{
 const p=await devices(t,1190)
 assert.equal(await p.locator('.terminal-request,.mirror-modes,.sharing-banner').count(),0)
 assert.equal(await p.getByText(/^(Terminal|Màn hình PC|Chạy trên Android)$/).count(),0)
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(t=>['terminalPhone','terminalRun','devicePolicy','castStart','mirror'].includes(t.op)).length),0)
})
