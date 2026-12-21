// Cada teste sobe a própria app (E2EApp → WebApplicationFactory). Duas subindo ao mesmo tempo disputam o logger de
// bootstrap do Serilog ("The logger is already frozen"); as classes de teste rodam uma de cada vez.
[assembly: Xunit.CollectionBehavior(DisableTestParallelization = true)]
