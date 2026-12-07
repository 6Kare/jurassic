// Property access on objects and prototype chains, defineProperty, accessors, Object.* functions.
function run() {
    let total = 0;
    const proto = { greet() { return this.name.length; } };
    for (let i = 0; i < 10000; i++) {
        const o = Object.create(proto);
        o.name = 'n' + (i % 100);
        Object.defineProperty(o, 'hidden', { value: i, enumerable: false });
        Object.defineProperty(o, 'computed', { get() { return this.hidden * 2; }, enumerable: true, configurable: true });
        total += o.greet() + o.computed + Object.keys(o).length;
        const copy = Object.assign({}, o, { extra: 1 });
        total += Object.entries(copy).length + (Object.hasOwn(copy, 'name') ? 1 : 0);
        if (i % 100 === 0) {
            const frozen = Object.freeze({ a: 1, nested: { b: 2 } });
            total += Object.isFrozen(frozen) ? 1 : 0;
            total += Object.getOwnPropertyNames(Object.fromEntries([['x', 1], ['y', 2]])).length;
        }
        const dynamic = {};
        for (let k = 0; k < 10; k++) dynamic['p' + k] = k;
        for (const key in dynamic) total += dynamic[key];
        total += 'p5' in dynamic ? 1 : 0;
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "100539300")
        throw new Error('wrong result: ' + actual);
}
