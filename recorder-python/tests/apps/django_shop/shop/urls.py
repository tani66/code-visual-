from django.urls import include, path
from rest_framework.routers import DefaultRouter

from . import views

router = DefaultRouter()
router.register("rest", views.OrderViewSet)

urlpatterns = [
    path("orders/add", views.add_order),
    path("orders/<int:pk>", views.OrderView.as_view()),
    path("count", views.count_orders),
    path("", include(router.urls)),
]
