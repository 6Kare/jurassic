// Object and array destructuring: declarations, parameters, defaults, rest, assignment.
function point({ x, y = 0, ...rest }) { return x + y + Object.keys(rest).length; }
function pair([a, b = 1, ...others]) { return a * b + others.length; }
function run() {
    let total = 0;
    const objects = [];
    for (let i = 0; i < 100; i++) objects.push({ x: i, y: i % 3, z: 1, w: 2 });
    for (let round = 0; round < 250; round++) {
        for (const o of objects) {
            const { x, y: yy, missing = 5 } = o;
            total += x + yy + missing;
            total += point(o);
        }
        for (let i = 0; i < 100; i++) {
            const [a, , c = 3, ...rest] = [i, 1, undefined, 4, 5];
            total += a + c + rest.length + pair([i, 2, 3, 4]);
            let p = 1, q = 2;
            [p, q] = [q, p];
            ({ x: p } = { x: p + q });
            total += p;
        }
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "6662000")
        throw new Error('wrong result: ' + actual);
}
