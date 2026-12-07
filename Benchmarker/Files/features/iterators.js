// for-of over arrays, strings, Maps, Sets and custom iterables; iterator helpers; Array.from.
class Countdown {
    constructor(n) { this.n = n; }
    [Symbol.iterator]() { let n = this.n; return { next: () => n > 0 ? { value: n--, done: false } : { value: undefined, done: true } }; }
}
function run() {
    let total = 0;
    const array = Array.from({ length: 1000 }, (_, i) => i);
    const map = new Map(array.map(i => [i, i * 2]));
    for (let round = 0; round < 50; round++) {
        for (const v of array) total += v;
        for (const [k, v] of map) total += v - k;
        for (const ch of 'abcdefghij') total += ch.length;
        for (const v of new Countdown(200)) total += v;
        total += Array.from(new Countdown(100)).length;
        total += Iterator.from(array.values()).filter(x => x % 3 === 0).map(x => x * 2).take(100).reduce((a, b) => a + b, 0);
        total += [...array.entries()].length + Object.entries({ a: 1, b: 2 }).length;
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "52495600")
        throw new Error('wrong result: ' + actual);
}
