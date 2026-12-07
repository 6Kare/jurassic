// Spread in calls, array literals and object literals; rest parameters.
function sum(...values) { let s = 0; for (const v of values) s += v; return s; }
function first(a, ...rest) { return a + rest.length; }
function run() {
    let total = 0;
    const base = [1, 2, 3, 4, 5];
    const defaults = { a: 1, b: 2, c: 3 };
    for (let i = 0; i < 10000; i++) {
        const copy = [...base, i, ...base];
        total += sum(...copy) + first(...base) + Math.max(...base);
        const merged = { ...defaults, b: i, d: 4 };
        total += merged.a + merged.b + merged.c + merged.d;
        const chars = [...'abc'];
        total += chars.length;
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "100500000")
        throw new Error('wrong result: ' + actual);
}
