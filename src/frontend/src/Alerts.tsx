import { useEffect,useState } from 'react'
import { Link,useParams } from 'react-router-dom'
type Alert={id:string;kind:string;message:string;createdAt:string;acknowledgedAt:string|null;resolvedAt:string|null;productId:string};type Product={id:string;name:string}
export default function Alerts({api}:{api:<T>(path:string,method?:string,data?:unknown)=>Promise<T>}){
 const {id}=useParams();const base=`/api/companies/${id}`;const [items,setItems]=useState<Alert[]>([]);const [products,setProducts]=useState<Product[]>([]);const [error,setError]=useState('');const [showHistory,setShowHistory]=useState(false)
 async function load(){const [a,p]=await Promise.all([api<Alert[]>(`${base}/alerts`),api<Product[]>(`${base}/catalog/products`)]);setItems(a);setProducts(p)}
 useEffect(()=>{Promise.all([api<Alert[]>(`${base}/alerts`),api<Product[]>(`${base}/catalog/products`)]).then(([a,p])=>{setItems(a);setProducts(p)}).catch(e=>setError(e.message))},[api,base])
 async function refresh(){try{await api(`${base}/alerts/refresh`,'POST');await load()}catch(e){setError((e as Error).message)}}
 async function acknowledge(id:string){try{await api(`${base}/alerts/${id}/acknowledge`,'PATCH');await load()}catch(e){setError((e as Error).message)}}
 return <main><Link to={`/empresas/${id}`}>← Empresa</Link><h1>Alertas</h1>{error&&<p role="alert">{error}</p>}<button onClick={()=>void refresh()}>Atualizar alertas</button> <label>Mostrar resolvidos<input type="checkbox" checked={showHistory} onChange={e=>setShowHistory(e.target.checked)}/></label><ul>{items.filter(a=>showHistory||!a.resolvedAt).map(a=><li key={a.id}>{products.find(p=>p.id===a.productId)?.name||'Produto'} — {a.message} — {a.resolvedAt?'Resolvido':a.acknowledgedAt?'Ciente':'Pendente'} {!a.acknowledgedAt&&!a.resolvedAt&&<button onClick={()=>void acknowledge(a.id)}>Marcar como ciente</button>}</li>)}</ul></main>
}
