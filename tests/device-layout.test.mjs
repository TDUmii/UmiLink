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
     assert.equal(g.cells.length,8);assert.equal(g.switches.length,7)
     assert.equal(g.columns,g.width>=790?4:2)
     assert.equal(g.clipped,false);assert.equal(g.overflow,false)
     assert.ok(g.badge.y<g.header.y+g.header.h&&Math.abs(g.badge.y+g.badge.h/2-g.title.y-g.title.h/2)<1)
     for(let i=0;i<8;i++){
       const cell=g.cells[i]
       assert.ok(Math.abs(cell.h-g.cells[0].h)<1&&Math.abs(cell.w-g.cells[0].w)<1)
       assert.ok(Math.abs(cell.x-g.cells[i%g.columns].x)<1)
       assert.ok(Math.abs(cell.y-g.cells[Math.floor(i/g.columns)*g.columns].y)<1)
       if(i<7){
         assert.ok(Math.abs(g.switches[i].right-g.switches[i%g.columns].right)<1)
         assert.ok(Math.abs(g.switches[i].y+g.switches[i].h/2-cell.y-cell.h/2)<1)
         assert.ok(Math.abs(g.switches[i].x-groups[0].switches[i].x)<1)
       }
     }
   }
 }
})
test('The Terminal action keeps its own grid cell while unavailable and never sends a command on its own',async t=>{
 const p=await devices(t,1190)
 await p.evaluate(()=>{const q=window.qa;const next=structuredClone(q.pc);next.paired[1].terminal=false;q.message(next)})
 const actions=p.locator('.device-rights .terminal-request')
 await p.locator('.device-rights .terminal-request:disabled').waitFor()
 assert.equal(await actions.count(),2)
 assert.ok(await actions.nth(1).isDisabled());assert.ok(await actions.first().isEnabled())
 await actions.first().click();await p.getByRole('dialog').waitFor()
 assert.equal(await p.evaluate(()=>window.qa.tasks.filter(t=>['terminalPhone','terminalRun','devicePolicy'].includes(t.op)).length),0)
})
