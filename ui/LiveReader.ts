import type {Packet,Part} from './link'

// Only the current window of history lives in memory. The server can refer to
// an unchanged range by the exact request that supplied it, never by position
// alone. A lost frame or an old client falls back to a full page.
export interface LastPage {project:string;thread:string;rid:string;rows:Part[]}
export function assemblePage(p:Packet,last?:LastPage):Part[]|undefined{
 if(!Array.isArray(p.rows))return
 const r=p.reuse
 if(!r)return p.rows
 if(!last||p.append||last.project!==p.project||last.thread!==p.thread||last.rid!==r.baseline||
    !Number.isSafeInteger(r.start)||!Number.isSafeInteger(r.count)||r.start<0||r.count<1||
    r.start+r.count>last.rows.length||r.count+p.rows.length>100)return
 return last.rows.slice(r.start,r.start+r.count).concat(p.rows)
}
