import { readFileSync, writeFileSync } from 'node:fs';
const root = process.argv[2];
const scan = JSON.parse(readFileSync(process.argv[3], 'utf8'));
const files = [...new Set([...scan.A.files, ...scan.B.files])];
// same stripper as scan-math (copied by import of source text is awkward; re-implement minimal)
function strip(src){let o='',i=0,n=src.length,mode='code',td=[];while(i<n){const c=src[i],d=src[i+1];if(mode==='code'){if(c==='/'&&d==='/'){while(i<n&&src[i]!=='\n')i++;continue}if(c==='/'&&d==='*'){i+=2;while(i<n&&!(src[i]==='*'&&src[i+1]==='/')){if(src[i]==='\n')o+='\n';i++}i+=2;continue}if(c==='"'||c==="'"){const q=c;o+=q;i++;while(i<n&&src[i]!==q){if(src[i]==='\\')i++;if(src[i]==='\n')break;i++}o+=q;i++;continue}if(c==='`'){mode='tpl';o+='`';i++;continue}if(c==='{'&&td.length)td[td.length-1]++;if(c==='}'&&td.length){if(td[td.length-1]===0){td.pop();mode='tpl';o+='}';i++;continue}td[td.length-1]--}o+=c;i++;continue}if(c==='\\'){i+=2;continue}if(c==='`'){mode='code';o+='`';i++;continue}if(c==='$'&&d==='{'){mode='code';td.push(0);o+='${';i+=2;continue}if(c==='\n')o+='\n';i++}return o}
const res = {};
for (const f of files) {
  const code = strip(readFileSync(`${root}/${f}`, 'utf8'));
  const re = /(^|[^\w$.])Math\s*\.\s*(min|max|hypot|sin|cos|atan2|exp|round|sign|tan)\s*\(/g;
  let m;
  while ((m = re.exec(code))) {
    let i = re.lastIndex, depth = 1, commas = 0, spread = false, start = i;
    while (i < code.length && depth) { const c = code[i]; if ('([{'.includes(c)) depth++; else if (')]}'.includes(c)) depth--; else if (c === ',' && depth === 1) commas++; i++; }
    const args = code.slice(start, i - 1);
    if (/^\s*\.\.\./.test(args) || /,\s*\.\.\./.test(args)) spread = true;
    const trailing = /,\s*$/.test(args);
    const n = args.trim() ? commas + 1 - (trailing ? 1 : 0) : 0;
    const line = code.slice(0, m.index).split('\n').length + (m[1] === '\n' ? 1 : 0);
    const key = m[2];
    (res[key] ||= []).push({ f, line, n, spread, args: args.replace(/\s+/g, ' ').slice(0, 110) });
  }
}
for (const [k, v] of Object.entries(res)) {
  const by = {}; for (const x of v) { const kk = x.spread ? 'spread' : x.n; by[kk] = (by[kk] || 0) + 1; }
  console.log(k, 'calls(union)=' + v.length, JSON.stringify(by));
}
writeFileSync(process.argv[4], JSON.stringify(res, null, 1));
