import test from 'node:test'
import assert from 'node:assert/strict'
import {readFile} from 'node:fs/promises'
import {transform} from 'esbuild'

// Exercise the same pure geometry used by the WebView, including Node 22
// builds without native TypeScript loading.
const src=await readFile(new URL('../ui/deskGrid.ts',import.meta.url),'utf8')
const {code}=await transform(src,{loader:'ts',format:'esm'})
const grid=await import('data:text/javascript;base64,'+Buffer.from(code).toString('base64'))
function check(items,cols){
 const ids=new Set(),occupied=new Set()
 assert.ok(items.length>0)
 for(const t of items){
  assert.ok(!ids.has(t.id));ids.add(t.id)
  assert.ok(t.x>=0&&t.y>=0&&t.x+t.w<=cols&&t.y+t.h<=grid.rowLimit&&t.w>=grid.minWidth(t.id)&&t.h>=grid.minHeight(t.id)&&t.h<=6)
  for(let y=t.y;y<t.y+t.h;y++)for(let x=t.x;x<t.x+t.w;x++){
   const k=y*cols+x
   assert.ok(!occupied.has(k),'Two widgets in cell '+k)
   occupied.add(k)
  }
 }
 if(ids.has('tools'))assert.ok(!items.some(t=>grid.isAction(t.id)))
}
for(const orientation of ['portrait','landscape']){
 test('Grid stays disjoint and within bounds over 5,000 edits in '+orientation,()=>{
  let seed=91
  const random=n=>{seed=(Math.imul(seed,1664525)+1013904223)>>>0;return Math.floor((seed/2**32)*n)}
  const cols=grid.columns(orientation)
  let tiles=grid.defaultTiles(orientation,false)
  check(tiles,cols)
  for(let i=0;i<5000;i++){
   const t=tiles[random(tiles.length)],action=random(10)
   const before=JSON.stringify(tiles),original=tiles
   if(action===0)tiles=grid.addWidget(tiles,grid.widgetIds[random(grid.widgetIds.length)],cols)
   else if(action===1)tiles=grid.pack(tiles,cols)
   else if(action===2)tiles=grid.splitTools(tiles,cols)
   else if(action===3&&tiles.length>1)tiles=tiles.filter(cell=>cell!==t)
   else if(action===4&&i%23===0)tiles=grid.defaultTiles(orientation,true)
   else{
    const updated=grid.placeTile(tiles,{...t,x:random(15)-4,y:random(42)-4,w:random(13)-3,h:random(12)-3},cols)
    assert.deepEqual(updated.map(t=>t.id),tiles.map(t=>t.id))
    tiles=updated
   }
   assert.equal(JSON.stringify(original),before)
   check(tiles,cols)
  }
 })
}
test('Stored layout cannot smuggle arbitrary fields, duplicate controls or unknown tile names',()=>{
 const tiles=grid.defaultTiles('portrait',false)
 const read=value=>{
  globalThis.localStorage={getItem:()=>JSON.stringify(value)}
  try{return grid.readBoard('test')}finally{delete globalThis.localStorage}
 }
 const valid=read({portrait:tiles.map(t=>({...t,secret:'do not store'})),style:'bars',title:'not saved'})
 assert.deepEqual(valid.portrait,tiles)
 assert.equal(valid.style,'bars');assert.equal(Object.hasOwn(valid,'title'),false)
 for(const item of [{id:'__proto__'},{id:'mic'},{id:'cpu',y:-2},{id:'clock',y:0},{id:'clock',x:.5},{id:'clock',h:200}]){
  const b=read({style:'toString',portrait:[...tiles,{id:'clock',x:0,y:15,w:4,h:1,...item}]})
  assert.equal(b.portrait,undefined);assert.equal(b.style,'vinyl');assert.equal(b.saving,true)
 }
})
