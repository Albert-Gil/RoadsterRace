import { readFile } from 'node:fs/promises';
import { posix } from 'node:path';

export interface CpuCounters {
  usageUsec?: number;
  periods?: number;
  throttledPeriods?: number;
  throttledUsec?: number;
  localThrottledUsec?: number;
}
export interface CpuGroup {
  level: number;
  directory: string;
  quotaUsec: number | null;
  periodUsec: number;
  local: boolean;
}
const read = (path: string) => readFile(path, 'utf8').catch(() => '');
const decode = (path: string) => path.replace(/\\([0-7]{3})/g, (_, octal: string) => String.fromCharCode(parseInt(octal, 8)));

export function parseCpuCounters(stat: string, local = ''): CpuCounters {
  const readCounter = (input: string, name: string) => {
    const match = input.match(new RegExp('^' + name + ' (\\d+)$', 'm'));
    return match ? Number(match[1]) : undefined;
  };
  return {
    usageUsec: readCounter(stat, 'usage_usec'),
    periods: readCounter(stat, 'nr_periods'),
    throttledPeriods: readCounter(stat, 'nr_throttled'),
    throttledUsec: readCounter(stat, 'throttled_usec'),
    localThrottledUsec: readCounter(local, 'throttled_usec'),
  };
}

export async function visibleCpuGroups(): Promise<CpuGroup[]> {
  if (process.platform !== 'linux') return [];
  const [groups, mounts] = await Promise.all([read('/proc/self/cgroup'), read('/proc/self/mountinfo')]);
  const member = groups.match(/^0::(\/.*)$/m)?.[1];
  const mount = mounts.split('\n').find(line => line.split(' - ')[1]?.startsWith('cgroup2 '))?.split(' ');
  if (!member || !mount) return [];
  const root = decode(mount[3]), mountPoint = decode(mount[4]);
  const relative = member === root ? '' : member.startsWith(root + '/') ? member.slice(root.length) : member;
  let directory = posix.resolve(mountPoint, '.' + (relative.startsWith('/') ? relative : '/' + relative));
  const result: CpuGroup[] = [];
  // Include visible limiting ancestors. A private cgroup namespace can hide outer quotas.
  for (let level = 0; directory === mountPoint || directory.startsWith(mountPoint + '/'); level++) {
    const [limit, stat, local] = await Promise.all([read(directory + '/cpu.max'), read(directory + '/cpu.stat'), read(directory + '/cpu.stat.local')]);
    const value = limit.trim().match(/^(max|\d+) (\d+)$/);
    if (value && stat && (result.length === 0 || value[1] !== 'max')) {
      result.push({ level, directory, quotaUsec: value[1] === 'max' ? null : Number(value[1]),
        periodUsec: Number(value[2]), local: local.includes('throttled_usec ') });
    }
    if (directory === mountPoint) break;
    directory = posix.dirname(directory);
  }
  return result;
}

export async function sampleCpuGroup(group: CpuGroup) {
  const [stat, local] = await Promise.all([
    read(group.directory + '/cpu.stat'), group.local ? read(group.directory + '/cpu.stat.local') : '',
  ]);
  return { level: group.level, quotaUsec: group.quotaUsec, periodUsec: group.periodUsec,
    counters: stat ? parseCpuCounters(stat, local) : null };
}
