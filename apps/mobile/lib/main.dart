import 'dart:convert';

import 'package:flutter/material.dart';
import 'package:http/http.dart' as http;

const apiBaseUrl = String.fromEnvironment(
  'MONEY_FLOW_API',
  defaultValue: 'http://10.0.2.2:5080',
);

void main() => runApp(const MoneyFlowApp());

class MoneyFlowApp extends StatelessWidget {
  const MoneyFlowApp({super.key});

  @override
  Widget build(BuildContext context) {
    const ink = Color(0xFF1D2634);
    return MaterialApp(
      title: 'Money Flow',
      debugShowCheckedModeBanner: false,
      theme: ThemeData(
        useMaterial3: true,
        colorScheme: ColorScheme.fromSeed(seedColor: const Color(0xFF6B62E9)),
        scaffoldBackgroundColor: const Color(0xFFF8FAF9),
        textTheme: ThemeData.light().textTheme.apply(bodyColor: ink, displayColor: ink),
      ),
      home: const DashboardScreen(),
    );
  }
}

class DashboardScreen extends StatefulWidget {
  const DashboardScreen({super.key});

  @override
  State<DashboardScreen> createState() => _DashboardScreenState();
}

class _DashboardScreenState extends State<DashboardScreen> {
  late Future<Map<String, dynamic>> _dashboard = _loadDashboard();

  Future<Map<String, dynamic>> _loadDashboard() async {
    final response = await http.get(Uri.parse('$apiBaseUrl/api/dashboard'));
    if (response.statusCode != 200) throw Exception('Could not load your dashboard');
    return jsonDecode(response.body) as Map<String, dynamic>;
  }

  Future<void> _refresh() async {
    setState(() => _dashboard = _loadDashboard());
    await _dashboard;
  }

  String _money(dynamic value) {
    final amount = (value as num?)?.toDouble() ?? 0;
    return '₹${amount.toStringAsFixed(amount % 1 == 0 ? 0 : 2)}';
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      body: SafeArea(
        child: RefreshIndicator(
          onRefresh: _refresh,
          child: FutureBuilder<Map<String, dynamic>>(
            future: _dashboard,
            builder: (context, snapshot) {
              if (snapshot.hasError) {
                return ListView(children: [
                  const SizedBox(height: 150),
                  const Icon(Icons.cloud_off_outlined, size: 42, color: Color(0xFF9AA5AE)),
                  const SizedBox(height: 12),
                  const Center(child: Text('Connect to the Money Flow API to see your balances.')),
                  Center(child: TextButton(onPressed: _refresh, child: const Text('Try again'))),
                ]);
              }
              if (!snapshot.hasData) return const Center(child: CircularProgressIndicator());
              final data = snapshot.data!;
              final wallets = (data['wallets'] as List<dynamic>? ?? []).cast<Map<String, dynamic>>();
              final spends = (data['recentSpends'] as List<dynamic>? ?? []).cast<Map<String, dynamic>>();
              final taken = (data['activeCashTaken'] as List<dynamic>? ?? []).cast<Map<String, dynamic>>();
              return ListView(
                padding: const EdgeInsets.fromLTRB(20, 16, 20, 32),
                children: [
                  Row(children: [
                    Container(width: 38, height: 38, alignment: Alignment.center, decoration: BoxDecoration(color: const Color(0xFFE9E8FF), borderRadius: BorderRadius.circular(12)), child: const Text('m', style: TextStyle(color: Color(0xFF655DE1), fontSize: 24, fontWeight: FontWeight.w800))),
                    const SizedBox(width: 10),
                    const Expanded(child: Text('moneyflow', style: TextStyle(fontSize: 18, fontWeight: FontWeight.w800, letterSpacing: -0.6))),
                    IconButton(onPressed: _refresh, icon: const Icon(Icons.refresh_rounded)),
                  ]),
                  const SizedBox(height: 28),
                  const Text('YOUR MONEY, IN FLOW', style: TextStyle(fontSize: 9, letterSpacing: 1.5, color: Color(0xFF939EAA), fontWeight: FontWeight.w700)),
                  const SizedBox(height: 8),
                  const Text('Your money at a glance.', style: TextStyle(fontSize: 22, fontWeight: FontWeight.w800, letterSpacing: -0.7)),
                  const SizedBox(height: 20),
                  _SummaryCard(title: 'BALANCE AFTER GIVE-AWAY', amount: _money(data['balanceAfterGiveAway']), accent: const Color(0xFF6B62E9)),
                  const SizedBox(height: 10),
                  _SummaryCard(title: 'LATEST SALARY', amount: _money((data['latestSalary'] as Map<String, dynamic>?)?['amount']), accent: const Color(0xFF25876C)),
                  const SizedBox(height: 10),
                  _SummaryCard(title: 'ALL-TIME SAVINGS', amount: _money(data['savings']), accent: const Color(0xFFD29138)),
                  const SizedBox(height: 25),
                  const Text('Your wallets', style: TextStyle(fontSize: 17, fontWeight: FontWeight.w700)),
                  const SizedBox(height: 10),
                  ...wallets.map((wallet) => Padding(
                    padding: const EdgeInsets.only(bottom: 9),
                    child: _WalletCard(wallet: wallet, money: _money),
                  )),
                  const SizedBox(height: 15),
                  _ListCard(
                    title: 'Recent spends',
                    items: spends.take(4).map((spend) => '${spend['item']}  ·  ${spend['method']}    −${_money(spend['amount'])}').toList(),
                  ),
                  const SizedBox(height: 12),
                  _ListCard(
                    title: 'Active cash taken',
                    items: taken.take(4).map((item) => '${item['id']}    ${_money(item['left'])} left').toList(),
                  ),
                  const SizedBox(height: 12),
                  if ((data['pendingLoans'] as List<dynamic>? ?? []).isNotEmpty)
                    _ListCard(
                      title: 'Pending loans',
                      items: (data['pendingLoans'] as List<dynamic>).take(4).map((loan) => '${loan['person']}    ${_money(loan['left'])} outstanding').toList(),
                    ),
                ],
              );
            },
          ),
        ),
      ),
    );
  }
}

class _SummaryCard extends StatelessWidget {
  const _SummaryCard({required this.title, required this.amount, required this.accent});
  final String title;
  final String amount;
  final Color accent;

  @override
  Widget build(BuildContext context) => Container(
        padding: const EdgeInsets.all(16),
        decoration: BoxDecoration(color: Colors.white, border: Border.all(color: const Color(0xFFEBEFF0)), borderRadius: BorderRadius.circular(12)),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(title, style: const TextStyle(fontSize: 9, letterSpacing: 1.2, color: Color(0xFF9AA4AC), fontWeight: FontWeight.w700)),
          const SizedBox(height: 8),
          Text(amount, style: TextStyle(fontSize: 24, fontWeight: FontWeight.w800, color: accent, letterSpacing: -0.7)),
        ]),
      );
}

class _WalletCard extends StatelessWidget {
  const _WalletCard({required this.wallet, required this.money});
  final Map<String, dynamic> wallet;
  final String Function(dynamic) money;

  @override
  Widget build(BuildContext context) {
    final name = (wallet['wallet'] as String? ?? '').replaceAll('UPILight', 'UPI Light');
    return Container(
      padding: const EdgeInsets.all(15),
      decoration: BoxDecoration(color: Colors.white, border: Border.all(color: const Color(0xFFEBEFF0)), borderRadius: BorderRadius.circular(12)),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Text(name, style: const TextStyle(fontWeight: FontWeight.w700)),
        const SizedBox(height: 10),
        Text('${money(wallet['left'])} left', style: const TextStyle(fontSize: 21, fontWeight: FontWeight.w800, letterSpacing: -0.6)),
        const SizedBox(height: 8),
        Row(children: [Text('Total  ${money(wallet['total'])}', style: const TextStyle(fontSize: 11, color: Color(0xFF8F9AA3))), const SizedBox(width: 18), Text('Spent  ${money(wallet['spent'])}', style: const TextStyle(fontSize: 11, color: Color(0xFF8F9AA3)))]),
      ]),
    );
  }
}

class _ListCard extends StatelessWidget {
  const _ListCard({required this.title, required this.items});
  final String title;
  final List<String> items;

  @override
  Widget build(BuildContext context) => Container(
        padding: const EdgeInsets.all(15),
        decoration: BoxDecoration(color: Colors.white, border: Border.all(color: const Color(0xFFEBEFF0)), borderRadius: BorderRadius.circular(12)),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(title, style: const TextStyle(fontWeight: FontWeight.w700, fontSize: 13)),
          const SizedBox(height: 7),
          if (items.isEmpty) const Text('Nothing to show yet.', style: TextStyle(fontSize: 11, color: Color(0xFF9AA4AC))),
          ...items.map((item) => Padding(padding: const EdgeInsets.symmetric(vertical: 7), child: Text(item, style: const TextStyle(fontSize: 11)))),
        ]),
      );
}
