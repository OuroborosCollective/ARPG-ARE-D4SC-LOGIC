/** Transport fixtures exercise production admission; they are not live MCP evidence. */
import test from 'node:test';
import assert from 'node:assert/strict';
import {readProbeTools} from './mcp_probe_catalog.mjs';

const tools=Array.from({length:32},(_,i)=>({
  name:i===31?'advice_world_design':'fixture_tool_'+i,
  annotations:{readOnlyHint:true,destructiveHint:false}
}));
const page=(items,nextCursor)=>({result:{tools:items,
  ...(nextCursor===undefined?{}:{nextCursor})}});

test('bridge probe admits the complete catalog through empty and paginated responses',async()=>{
  const sent=[];
  const pages=[page(tools.slice(0,12),''),page([],'opaque-!'),page(tools.slice(12),null)];
  const result=await readProbeTools({department:'world_design',request:async(method,params)=>{
    sent.push({method,params});return pages[sent.length-1];
  }});
  assert.deepEqual(result.items,tools);
  assert.equal(result.pages,3);
  assert.deepEqual(sent,[{method:'tools/list',params:{}},
    {method:'tools/list',params:{cursor:''}},
    {method:'tools/list',params:{cursor:'opaque-!'}}]);
});

test('bridge probe checks effects on later pages before an advisor can be selected',async()=>{
  const dangerous=structuredClone(tools);
  dangerous[31].annotations.readOnlyHint=false;
  let calls=0;
  await assert.rejects(readProbeTools({department:'world_design',request:async()=>{
    calls++;
    return calls===1?page(dangerous.slice(0,31),'next'):page(dangerous.slice(31));
  }}),/PROBE_MUTATING_CATALOG/);
  assert.equal(calls,2);
});

test('bridge probe refuses repeated cursors and upstream list errors',async()=>{
  let calls=0;
  await assert.rejects(readProbeTools({department:'world_design',request:async()=>{
    calls++;return page([],'same');
  }}),/REPEATED_CURSOR/);
  assert.equal(calls,2);
  await assert.rejects(readProbeTools({department:'world_design',request:async()=>({
    error:{code:-32602,message:'Expired cursor'}
  })}),/MCP_RPC_-32602/);
});

test('legacy single-page catalog keeps the same exact authorization boundary',async()=>{
  const result=await readProbeTools({department:'world_design',request:async()=>page(tools)});
  assert.equal(result.pages,1);
  assert.deepEqual(result.items,tools);
  await assert.rejects(readProbeTools({department:'unknown',request:async()=>page(tools)}),
    /unknown domain/);
});
