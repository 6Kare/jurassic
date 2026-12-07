// WeakMap, WeakSet and WeakRef.
function run() {
    let total = 0;
    for (let round = 0; round < 20; round++) {
        const cache = new WeakMap(), seen = new WeakSet(), objects = [];
        for (let i = 0; i < 3000; i++) {
            const o = { i };
            objects.push(o);
            cache.set(o, i * 2);
            if (i % 2 === 0) seen.add(o);
        }
        for (const o of objects) {
            total += cache.get(o);
            if (seen.has(o)) total += 1;
        }
        for (let i = 0; i < 1000; i++) {
            const ref = new WeakRef(objects[i]);
            total += ref.deref().i;
        }
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "189960000")
        throw new Error('wrong result: ' + actual);
}
