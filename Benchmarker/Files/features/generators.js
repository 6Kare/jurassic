// Generators: iteration, yield*, return values, generator methods, infinite sequences.
function* range(start, end) { for (let i = start; i < end; i++) yield i; }
function* concat(a, b) { yield* a; yield* b; return 'done'; }
function* fibonacci() { let [a, b] = [0, 1]; for (;;) { yield a; [a, b] = [b, (a + b) % 1000007]; } }
const tree = {
    value: 1, children: [{ value: 2, children: [] }, { value: 3, children: [{ value: 4, children: [] }] }],
    *[Symbol.iterator]() { yield this.value; for (const child of this.children) yield* tree[Symbol.iterator].call(child); },
};
function run() {
    let total = 0;
    for (let round = 0; round < 100; round++) {
        for (const v of concat(range(0, 500), range(500, 1000))) total += v;
        const it = fibonacci();
        for (let i = 0; i < 500; i++) total = (total + it.next().value) % 1000000007;
        for (const v of tree) total += v;
        const gen = range(0, 10);
        gen.next(); total += gen.return(5).value;
    }
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "424148639")
        throw new Error('wrong result: ' + actual);
}
