// Array methods: callbacks (map, filter, reduce, find, some, every), sort, flat, splice,
// the copying methods (toSorted, toReversed, with), and holes.
function run() {
    let total = 0;
    const base = Array.from({ length: 1000 }, (_, i) => (i * 7919) % 1000);
    for (let round = 0; round < 25; round++) {
        total += base.map(x => x * 2).filter(x => x % 3 === 0).reduce((a, b) => a + b, 0);
        total += base.find(x => x > 990) + base.findIndex(x => x === 500) + base.findLast(x => x < 5) + base.indexOf(42);
        total += (base.some(x => x > 998) ? 1 : 0) + (base.every(x => x >= 0) ? 1 : 0) + (base.includes(7) ? 1 : 0);
        const sorted = base.toSorted((a, b) => a - b);
        total += sorted[0] + sorted[999] + base.toReversed()[0] + base.with(0, 5)[0];
        const copy = base.slice();
        copy.sort();
        copy.splice(10, 5, 1, 2, 3);
        copy.reverse();
        total += copy.length + copy[0];
        total += [[1, 2], [3, [4, 5]]].flat(Infinity).length + base.flatMap(x => x % 100 === 0 ? [x, x] : []).length;
        const stack = [];
        for (let i = 0; i < 1000; i++) stack.push(i);
        while (stack.length) total += stack.pop() & 1;
        const queue = base.slice(0, 200);
        while (queue.length) total += queue.shift() & 1;
        total += Object.groupBy(base, x => x % 2 ? 'odd' : 'even').odd.length;
        total += new Array(100).fill(1).copyWithin(0, 50).length + Array.of(1, 2, 3).at(-1) + base.keys().next().value;
        const holes = [1, , 3];
        total += holes.length + holes.filter(() => true).length;
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "8499975")
        throw new Error('wrong result: ' + actual);
}
