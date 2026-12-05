import assert from 'node:assert/strict';
import {collectMcpList} from './mcp_pagination.mjs';

/** Probe admission only. The caller supplies its already selected MCP transport. */
export async function readProbeTools({request,department}){
  const {items:tools,pages}=await collectMcpList({method:'tools/list',request,maxItems:32});
  assert.equal(tools.length,32);
  assert.ok(tools.some(tool=>tool.name==='advice_'+department),'unknown domain');
  assert.ok(tools.every(tool=>tool.annotations?.readOnlyHint===true&&
                              tool.annotations?.destructiveHint===false),'PROBE_MUTATING_CATALOG');
  return {items:tools,pages};
}
