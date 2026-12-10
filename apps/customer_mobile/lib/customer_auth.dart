import 'dart:convert';

import 'package:firebase_auth/firebase_auth.dart';
import 'package:firebase_core/firebase_core.dart';
import 'package:flutter/foundation.dart';
import 'package:http/http.dart' as http;

const firebaseTestMode = bool.fromEnvironment('FIREBASE_TEST_MODE');
const apiBaseUrl = String.fromEnvironment('API_BASE_URL');
const firebaseTestPhones = String.fromEnvironment('FIREBASE_TEST_PHONES');

Future<void> initializeCustomerFirebase() async {
  if (!firebaseTestMode) return;
  const projectId = String.fromEnvironment('FIREBASE_PROJECT_ID');
  const apiKey = String.fromEnvironment('FIREBASE_API_KEY');
  const appId = String.fromEnvironment('FIREBASE_APP_ID');
  const senderId = String.fromEnvironment('FIREBASE_SENDER_ID');
  if ([
    projectId,
    apiKey,
    appId,
    senderId,
    apiBaseUrl,
    firebaseTestPhones,
  ].any((v) => v.isEmpty)) {
    throw StateError(
      'Firebase test project and API configuration are required.',
    );
  }
  await Firebase.initializeApp(
    options: const FirebaseOptions(
      apiKey: apiKey,
      appId: appId,
      messagingSenderId: senderId,
      projectId: projectId,
    ),
  );
}

class CustomerSession {
  const CustomerSession(
    this.id,
    this.phoneNumber,
    this.displayName,
    this.status,
  );
  final String id;
  final String phoneNumber;
  final String displayName;
  final String status;
}

class FirebaseTestCustomerAuth {
  FirebaseTestCustomerAuth({FirebaseAuth? auth, http.Client? client})
    : _auth = auth ?? FirebaseAuth.instance,
      _client = client ?? http.Client();

  final FirebaseAuth _auth;
  final http.Client _client;
  String? _verificationId;

  Future<void> sendCode(
    String phone, {
    required void Function() onCodeSent,
    required void Function(String) onError,
    required void Function() onAutoVerified,
  }) async {
    if (!firebaseTestPhones.split(',').map((v) => v.trim()).contains(phone)) {
      onError('Use a phone number configured for this Firebase test project.');
      return;
    }
    if (kIsWeb) {
      onError('Firebase test phone sign-in is available in the mobile build.');
      return;
    }
    await _auth.verifyPhoneNumber(
      phoneNumber: phone,
      verificationCompleted: (credential) async {
        try {
          await _auth.signInWithCredential(credential);
          onAutoVerified();
        } catch (error) {
          onError(error.toString());
        }
      },
      verificationFailed: (error) => onError(error.message ?? error.code),
      codeSent: (id, _) {
        _verificationId = id;
        onCodeSent();
      },
      codeAutoRetrievalTimeout: (id) => _verificationId = id,
    );
  }

  Future<CustomerSession> verifyCode(String otp) async {
    final id = _verificationId;
    if (id == null) throw StateError('Request a test OTP first.');
    await _auth.signInWithCredential(
      PhoneAuthProvider.credential(verificationId: id, smsCode: otp),
    );
    return await restore() ??
        (throw StateError('Firebase session was not restored.'));
  }

  Future<CustomerSession?> restore() async {
    final user = _auth.currentUser;
    if (user == null) return null;
    final token = await user.getIdToken(true);
    if (token == null || token.isEmpty) {
      throw StateError('Firebase ID token is unavailable.');
    }
    final response = await _client.post(
      Uri.parse(
        '${apiBaseUrl.replaceAll(RegExp(r"/$"), '')}/api/v1/customer/session',
      ),
      headers: {'Authorization': 'Bearer $token'},
    );
    if (response.statusCode != 200) {
      if (response.statusCode == 401 || response.statusCode == 403) {
        await _auth.signOut();
      }
      throw StateError(
        'Customer session rejected by the API (${response.statusCode}).',
      );
    }
    final data = jsonDecode(response.body) as Map<String, dynamic>;
    return CustomerSession(
      data['id'] as String,
      data['phoneNumber'] as String,
      data['displayName'] as String,
      data['status'] as String,
    );
  }

  Future<String?> freshIdToken() async => _auth.currentUser?.getIdToken(true);

  Future<void> logout() => _auth.signOut();
}
