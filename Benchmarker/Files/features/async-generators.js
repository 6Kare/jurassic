// Async generators, for await, Symbol.asyncIterator, Array.fromAsync.
async function* numbers(n) { for (let i = 0; i < n; i++) yield await Promise.resolve(i); }
async function* mapped(source, f) { for await (const v of source) yield f(v); }
const asyncIterable = {
    [Symbol.asyncIterator]() { let i = 0; return { next: () => Promise.resolve(i < 100 ? { value: i++, done: false } : { value: undefined, done: true }) }; },
};
async function run() {
    let total = 0;
    for (let round = 0; round < 20; round++) {
        for await (const v of mapped(numbers(200), x => x * 2)) total += v;
        for await (const v of asyncIterable) total += v;
        for await (const v of [1, Promise.resolve(2), 3]) total += v;
        total += (await Array.fromAsync(numbers(50))).length;
    }
    return total;
}
let result;
run().then(r => { result = r; });

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "896120")
        throw new Error('wrong result: ' + actual);
}
