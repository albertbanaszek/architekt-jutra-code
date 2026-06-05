package pl.devstyle.aj.api;

import jakarta.servlet.http.HttpServletRequest;
import org.springframework.http.HttpMethod;
import org.springframework.stereotype.Controller;
import org.springframework.web.bind.annotation.ControllerAdvice;
import org.springframework.web.bind.annotation.ExceptionHandler;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.servlet.resource.NoResourceFoundException;

@Controller
public class SpaForwardController {

    private static boolean isReservedPath(String path) {
        return path.startsWith("/api/")
                || path.startsWith("/assets/")
                || path.startsWith("/v3/api-docs")
                || path.startsWith("/swagger-ui");
    }

    @GetMapping(value = "/{path:[^\\.]*}")
    public String forwardSingle(HttpServletRequest request) throws NoResourceFoundException {
        return forwardOrThrow(request);
    }

    @GetMapping(value = "/**/{path:[^\\.]*}")
    public String forwardNested(HttpServletRequest request) throws NoResourceFoundException {
        return forwardOrThrow(request);
    }

    private String forwardOrThrow(HttpServletRequest request) throws NoResourceFoundException {
        if (isReservedPath(request.getRequestURI())) {
            throw new NoResourceFoundException(HttpMethod.GET, request.getRequestURI(), request.getRequestURI());
        }
        return "forward:/index.html";
    }

    @ControllerAdvice
    static class SpaExceptionHandler {

        @ExceptionHandler(NoResourceFoundException.class)
        public String handleNoResource(HttpServletRequest request, NoResourceFoundException ex)
                throws NoResourceFoundException {
            if (isReservedPath(request.getRequestURI())) {
                throw ex;
            }
            return "forward:/index.html";
        }
    }
}
