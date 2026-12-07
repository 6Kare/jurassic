// Object literals: computed keys, shorthand properties and methods, getters and setters,
// __proto__.
function run() {
    let total = 0;
    for (let i = 0; i < 50000; i++) {
        const key = 'k' + (i % 10);
        const o = {
            [key]: i, i, _v: 1,
            get v() { return this._v; }, set v(x) { this._v = x; },
            method() { return this.i + 1; },
            ['m' + (i % 3)]() { return 2; },
            __proto__: { inherited: 3 },
        };
        o.v = i % 7;
        total += o[key] + o.v + o.method() + o['m' + (i % 3)]() + o.inherited;
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "2500399997")
        throw new Error('wrong result: ' + actual);
}
