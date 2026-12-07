// Map and Set: insertion, lookup, deletion, iteration, Set methods, groupBy, upsert.
function run() {
    let total = 0;
    for (let round = 0; round < 20; round++) {
        const map = new Map();
        for (let i = 0; i < 5000; i++) map.set('key' + i, i);
        for (let i = 0; i < 5000; i += 2) total += map.get('key' + i);
        for (let i = 0; i < 5000; i += 3) map.delete('key' + i);
        total += map.size;
        const objectKeys = new Map();
        const keys = [];
        for (let i = 0; i < 1000; i++) { const k = { i }; keys.push(k); objectKeys.set(k, i); }
        for (const k of keys) total += objectKeys.get(k);
        const a = new Set(), b = new Set();
        for (let i = 0; i < 2000; i++) { a.add(i); if (i % 2 === 0) b.add(i); }
        total += a.union(b).size + a.intersection(b).size + a.difference(b).size + (b.isSubsetOf(a) ? 1 : 0);
        const counts = new Map();
        for (let i = 0; i < 2000; i++) counts.set(i % 7, counts.getOrInsert(i % 7, 0) + 1);
        total += counts.get(3) + Map.groupBy(keys, k => k.i % 5).get(2).length;
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "135096400")
        throw new Error('wrong result: ' + actual);
}
