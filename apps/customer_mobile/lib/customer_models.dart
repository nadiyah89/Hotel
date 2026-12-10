class CustomerIdentity {
  const CustomerIdentity(
    this.id,
    this.phone,
    this.name,
    this.status, {
    required this.simulated,
  });
  final String id, phone, name, status;
  final bool simulated;
}

class CustomerProperty {
  const CustomerProperty(
    this.id,
    this.organizationId,
    this.name,
    this.description,
    this.address,
    this.city,
    this.countryCode,
    this.timeZoneId,
    this.publication,
    this.facilities,
    this.media,
    this.policies,
    this.roomTypes,
  );
  final String id,
      organizationId,
      name,
      description,
      address,
      city,
      countryCode,
      timeZoneId,
      publication;
  final List<CustomerFacility> facilities;
  final List<CustomerMedia> media;
  final List<CustomerPolicy> policies;
  final List<CustomerRoomType> roomTypes;
}

class CustomerFacility {
  const CustomerFacility(this.code, this.name);
  final String code, name;
}

class CustomerMedia {
  const CustomerMedia(this.kind, this.uri, this.altText, this.sortOrder);
  final String kind, uri, altText;
  final int sortOrder;
}

class CustomerPolicy {
  const CustomerPolicy(this.id, this.kind, this.text, this.effectiveFrom);
  final String id, kind, text;
  final DateTime effectiveFrom;
}

class CustomerRoomType {
  const CustomerRoomType(
    this.id,
    this.propertyId,
    this.name,
    this.maxOccupancy,
    this.ratePlanId,
    this.currency,
  );
  final String id, propertyId, name, ratePlanId, currency;
  final int maxOccupancy;
}

class CustomerAvailabilityNight {
  const CustomerAvailabilityNight(
    this.date,
    this.sellable,
    this.reserved,
    this.available,
  );
  final DateTime date;
  final int sellable, reserved, available;
}

class CustomerAvailability {
  CustomerAvailability(
    this.roomTypeId,
    this.checkIn,
    this.checkOut,
    this.availableRooms,
    List<CustomerAvailabilityNight> nights,
  ) : nights = List.unmodifiable(nights);
  final String roomTypeId;
  final DateTime checkIn, checkOut;
  final int availableRooms;
  final List<CustomerAvailabilityNight> nights;
}

class CustomerNightRate {
  const CustomerNightRate(this.date, this.baseAmount);
  final DateTime date;
  final double baseAmount;
}

class CustomerMoneyLine {
  const CustomerMoneyLine(this.code, this.amount);
  final String code;
  final double amount;
}

class CustomerPriceSnapshot {
  CustomerPriceSnapshot(
    this.currency,
    this.quantity,
    List<CustomerNightRate> nightly,
    List<CustomerMoneyLine> taxes,
    List<CustomerMoneyLine> charges,
    this.baseTotal,
    this.taxTotal,
    this.chargeTotal,
    this.grandTotal,
  ) : nightly = List.unmodifiable(nightly),
      taxes = List.unmodifiable(taxes),
      charges = List.unmodifiable(charges);
  final String currency;
  final int quantity;
  final List<CustomerNightRate> nightly;
  final List<CustomerMoneyLine> taxes, charges;
  final double baseTotal, taxTotal, chargeTotal, grandTotal;
}

class CustomerPolicySnapshot {
  CustomerPolicySnapshot(List<CustomerPolicy> policies)
    : policies = List.unmodifiable(policies);
  final List<CustomerPolicy> policies;
}

class CustomerBookingGuest {
  const CustomerBookingGuest(this.name, this.primary);
  final String name;
  final bool primary;
}

class CustomerBookingHistory {
  const CustomerBookingHistory(
    this.from,
    this.to,
    this.at,
    this.actorKind,
    this.reason,
  );
  final String? from;
  final String to, actorKind, reason;
  final DateTime at;
}

class CustomerBooking {
  CustomerBooking(
    this.id,
    this.customerId,
    this.organizationId,
    this.propertyId,
    this.roomTypeId,
    this.ratePlanId,
    this.checkIn,
    this.checkOut,
    this.quantity,
    this.paymentMode,
    this.status,
    this.price,
    this.policy,
    List<CustomerBookingGuest> guests,
    List<CustomerBookingHistory> history,
  ) : guests = List.unmodifiable(guests),
      history = List.unmodifiable(history);
  final String id,
      customerId,
      organizationId,
      propertyId,
      roomTypeId,
      ratePlanId,
      paymentMode,
      status;
  final DateTime checkIn, checkOut;
  final int quantity;
  final CustomerPriceSnapshot price;
  final CustomerPolicySnapshot policy;
  final List<CustomerBookingGuest> guests;
  final List<CustomerBookingHistory> history;
}

class CustomerBookingDraft {
  const CustomerBookingDraft(
    this.propertyId,
    this.roomTypeId,
    this.ratePlanId,
    this.checkIn,
    this.checkOut,
    this.quantity,
    this.paymentMode,
    this.guests,
    this.idempotencyKey,
  );
  final String propertyId, roomTypeId, ratePlanId, paymentMode, idempotencyKey;
  final DateTime checkIn, checkOut;
  final int quantity;
  final List<CustomerBookingGuest> guests;
}

DateTime customerDay(DateTime date) =>
    DateTime.utc(date.year, date.month, date.day);
String apiDate(DateTime date) =>
    '${date.year.toString().padLeft(4, '0')}-${date.month.toString().padLeft(2, '0')}-${date.day.toString().padLeft(2, '0')}';
