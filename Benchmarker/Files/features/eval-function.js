// eval (direct and indirect) and the Function constructor: code compiled at run time.
function run() {
    let total = 0;
    const globalEval = eval;
    for (let i = 0; i < 300; i++) {
        const local = i;
        total += eval('local * 2 + ' + (i % 10));
        total += globalEval('(' + i + ' + 1)');
        const f = new Function('a', 'b', 'return a * b + ' + (i % 5) + ';');
        total += f(i, 2);
    }
    for (let i = 0; i < 1000; i++) total += eval('1 + 1');
    return total;
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "228500")
        throw new Error('wrong result: ' + actual);
}
