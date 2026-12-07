// BigInt arithmetic, comparisons, conversions.
function run() {
    let factorial = 1n, fib = [0n, 1n], total = 0n;
    for (let round = 0; round < 20; round++) {
        factorial = 1n;
        for (let i = 1n; i <= 200n; i++) factorial *= i;
        fib = [0n, 1n];
        for (let i = 0; i < 500; i++) fib = [fib[1], fib[0] + fib[1]];
        for (let i = 0n; i < 2000n; i++) total += (i * i) % 97n + (i << 3n) - (i >> 1n);
        total += BigInt.asUintN(64, -1n) % 1000n + BigInt('123456789012345678901234567890') / 10n ** 20n;
    }
    return [factorial.toString().length, (fib[0] % 1000000n).toString(), total.toString(), (factorial > fib[0]) ? 1 : 0];
}
let result = run();

function benchmarkCheck() {
    const actual = JSON.stringify(result);
    if (actual !== "[375,\"294125\",\"24993152280\",1]")
        throw new Error('wrong result: ' + actual);
}
