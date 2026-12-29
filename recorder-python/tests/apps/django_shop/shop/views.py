import json

from django.http import JsonResponse
from django.shortcuts import get_object_or_404
from django.views import View
from django.views.decorators.csrf import csrf_exempt
from rest_framework import serializers, viewsets
from rest_framework.decorators import api_view
from rest_framework.response import Response

from .models import Order


@csrf_exempt
def add_order(request):
    data = json.loads(request.body)
    order = Order.objects.create(item=data["item"])
    order.reserve()
    return JsonResponse({"id": order.id, "quantity": order.quantity}, status=201)


class OrderView(View):
    def get(self, request, pk):
        order = get_object_or_404(Order, pk=pk)
        return JsonResponse({"item": order.item})


class OrderSerializer(serializers.ModelSerializer):
    class Meta:
        model = Order
        fields = ["id", "item", "quantity"]


class OrderViewSet(viewsets.ModelViewSet):
    """Everything about orders."""

    queryset = Order.objects.all()
    serializer_class = OrderSerializer


@api_view(["POST"])
def count_orders(request):
    return Response({"count": Order.objects.filter(item=request.data["item"]).count()})
