// Async functions, await on values and promises, async arrows and methods, error handling.
async function add(a, b) { return (await a) + (await b); }
const twice = async x => (await x) * 2;
class Service { async fetch(i) { if (i % 50 === 0) throw new Error('fail ' + i); return i; } }
async function run() {
    let total = 0;
    const service = new Service();
    for (let i = 0; i < 10000; i++) {
        total += await add(i, Promise.resolve(1));
        total += await twice(i % 10);
        try { total += await service.fetch(i); } catch (e) { total -= 1; }
    }
    return total;
}
let result;
run().then(r => { result = r; });

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "99094800")
        throw new Error('wrong result: ' + actual);
}
