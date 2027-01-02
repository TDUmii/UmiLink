import {mobile} from './link'
import {pinKey} from './pins'
import {forgetMentions} from './ComposerMenu'

// Android WebView may back sessionStorage with disk. Draft text stays in the
// current process and is removed from this map while the composer owns it.
const phoneDrafts=new Map<string,string>()
export function rememberDraft(key:string,value:string,target:string){
 if(!value.trim()){removeDraft(key);return true}
 if(!mobile){sessionStorage.setItem(key,value);return true}
 // Never silently evict another unsent draft. When opening an existing draft,
 // its slot becomes available immediately after the switch.
 if(phoneDrafts.size>=32&&!phoneDrafts.has(key)&&!phoneDrafts.has(target)&&key!==target)return false
 phoneDrafts.set(key,value)
 return true
}
export function loadDraft(key:string){
 if(!mobile)return sessionStorage.getItem(key)||''
 const value=phoneDrafts.get(key)||''
 phoneDrafts.delete(key)
 return value
}
export function removeDraft(key:string){
 if(mobile)phoneDrafts.delete(key)
 else sessionStorage.removeItem(key)
}
export function forgetPhoneData(id:string){
 if(!mobile||!id)return
 forgetMentions(id)
 for(const k of phoneDrafts.keys())if(k.startsWith('draft:'+id+':'))phoneDrafts.delete(k)
 const mode='codex-mode:1:'+id
 for(const k of Object.keys(localStorage)){
  if(k===pinKey(id)||k==='umi:desk:1:'+id||k==='umi:last-scheduled:1:'+id||k==='project:'+id||k===mode||k.startsWith(mode+':'))localStorage.removeItem(k)
 }
}
